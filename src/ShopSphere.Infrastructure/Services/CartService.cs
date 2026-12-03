using Microsoft.EntityFrameworkCore;
using ShopSphere.Application.Common;
using ShopSphere.Application.DTOs.Cart;
using ShopSphere.Application.Interfaces;
using ShopSphere.Domain.Entities;
using ShopSphere.Infrastructure.Persistence;

namespace ShopSphere.Infrastructure.Services;

public class CartService : ICartService
{
    // ----- Price rules (simple, fixed for now) -----
    // Discount: 5% off when the subtotal is ₹10,000 or more.
    private const decimal DiscountMinSubtotal = 10000m;
    private const decimal DiscountPercent = 5m;

    // Shipping: free when the subtotal is ₹999 or more, otherwise ₹49.
    private const decimal FreeShippingMinSubtotal = 999m;
    private const decimal ShippingFee = 49m;

    private const int MaxQuantityPerItem = 10;

    private readonly AppDbContext _dbContext;

    public CartService(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    // ---------------- GET CART ----------------
    public async Task<CartDto> GetCartAsync(int userId)
    {
        var cart = await LoadCartAsync(userId);
        return BuildCartDto(cart);
    }

    // ---------------- ADD ITEM ----------------
    public async Task<ServiceResult<CartDto>> AddItemAsync(int userId, AddCartItemRequest request)
    {
        var product = await _dbContext.Products.FindAsync(request.ProductId);
        if (product == null || !product.IsActive)
        {
            return ServiceResult<CartDto>.Failure("This product is not available.");
        }

        var cart = await LoadCartAsync(userId);

        // Create the cart the first time the customer adds something.
        if (cart == null)
        {
            cart = new Cart { UserId = userId };
            _dbContext.Carts.Add(cart);
        }

        // Is the product already in the cart? Then we increase the quantity.
        var existingItem = cart.Items.FirstOrDefault(i => i.ProductId == request.ProductId);
        int newQuantity = request.Quantity;
        if (existingItem != null)
        {
            newQuantity = existingItem.Quantity + request.Quantity;
        }

        if (newQuantity > MaxQuantityPerItem)
        {
            return ServiceResult<CartDto>.Failure($"You can buy at most {MaxQuantityPerItem} of one product.");
        }

        if (newQuantity > product.StockQuantity)
        {
            return ServiceResult<CartDto>.Failure(GetStockMessage(product.StockQuantity));
        }

        if (existingItem != null)
        {
            existingItem.Quantity = newQuantity;
        }
        else
        {
            cart.Items.Add(new CartItem { ProductId = product.Id, Quantity = newQuantity });
        }

        await _dbContext.SaveChangesAsync();

        // Load again so every item has its Product (name, price...).
        var updatedCart = await LoadCartAsync(userId);
        return ServiceResult<CartDto>.Success(BuildCartDto(updatedCart));
    }

    // ---------------- UPDATE QUANTITY ----------------
    public async Task<ServiceResult<CartDto>> UpdateItemAsync(int userId, int itemId, UpdateCartItemRequest request)
    {
        var cart = await LoadCartAsync(userId);

        // The item must be in THIS user's cart (a user cannot change someone else's cart).
        var item = cart?.Items.FirstOrDefault(i => i.Id == itemId);
        if (item == null)
        {
            return ServiceResult<CartDto>.Failure("Cart item not found.");
        }

        if (!item.Product.IsActive)
        {
            return ServiceResult<CartDto>.Failure("This product is not available any more. Please remove it.");
        }

        if (request.Quantity > item.Product.StockQuantity)
        {
            return ServiceResult<CartDto>.Failure(GetStockMessage(item.Product.StockQuantity));
        }

        item.Quantity = request.Quantity;
        await _dbContext.SaveChangesAsync();

        return ServiceResult<CartDto>.Success(BuildCartDto(cart));
    }

    // ---------------- REMOVE ITEM ----------------
    public async Task<ServiceResult<CartDto>> RemoveItemAsync(int userId, int itemId)
    {
        var cart = await LoadCartAsync(userId);

        var item = cart?.Items.FirstOrDefault(i => i.Id == itemId);
        if (cart == null || item == null)
        {
            return ServiceResult<CartDto>.Failure("Cart item not found.");
        }

        cart.Items.Remove(item);
        _dbContext.CartItems.Remove(item);
        await _dbContext.SaveChangesAsync();

        return ServiceResult<CartDto>.Success(BuildCartDto(cart));
    }

    // ---------------- CLEAR CART ----------------
    public async Task<CartDto> ClearCartAsync(int userId)
    {
        var cart = await LoadCartAsync(userId);

        if (cart != null)
        {
            _dbContext.CartItems.RemoveRange(cart.Items);
            cart.Items.Clear();
            await _dbContext.SaveChangesAsync();
        }

        return BuildCartDto(cart);
    }

    // ---------------- HELPERS ----------------

    // Loads the cart with its items, and each item with its product and images.
    private async Task<Cart?> LoadCartAsync(int userId)
    {
        return await _dbContext.Carts
            .Include(c => c.Items)
                .ThenInclude(i => i.Product)
                    .ThenInclude(p => p.Images)
            .FirstOrDefaultAsync(c => c.UserId == userId);
    }

    private static string GetStockMessage(int stock)
    {
        if (stock <= 0)
        {
            return "Sorry, this product is out of stock.";
        }

        return $"Only {stock} left in stock.";
    }

    // Works out all the numbers. This is the ONLY place where cart prices are calculated.
    private static CartDto BuildCartDto(Cart? cart)
    {
        var dto = new CartDto();

        if (cart == null)
        {
            return dto; // empty cart
        }

        foreach (var item in cart.Items.OrderBy(i => i.Id))
        {
            var product = item.Product;

            var itemDto = new CartItemDto
            {
                ItemId = item.Id,
                ProductId = product.Id,
                ProductName = product.Name,
                Sku = product.Sku,
                ImageUrl = product.Images.Where(img => img.IsMain).Select(img => img.ImageUrl).FirstOrDefault(),
                UnitPrice = product.Price,           // price from the database, not from the user
                Quantity = item.Quantity,
                LineTotal = product.Price * item.Quantity,
                AvailableStock = product.StockQuantity,
                IsAvailable = true
            };

            // Check the item is still OK to buy.
            if (!product.IsActive || product.IsDeleted)
            {
                itemDto.IsAvailable = false;
                itemDto.Message = "This product is not available any more.";
            }
            else if (item.Quantity > product.StockQuantity)
            {
                itemDto.IsAvailable = false;
                itemDto.Message = GetStockMessage(product.StockQuantity);
            }

            dto.Items.Add(itemDto);

            // Only available items count in the totals.
            if (itemDto.IsAvailable)
            {
                dto.Subtotal += itemDto.LineTotal;
                dto.TotalQuantity += itemDto.Quantity;
            }
            else
            {
                dto.HasProblems = true;
            }
        }

        // Discount
        if (dto.Subtotal >= DiscountMinSubtotal)
        {
            dto.Discount = Math.Round(dto.Subtotal * DiscountPercent / 100, 2);
        }

        // Shipping (nothing to ship = no fee)
        if (dto.Subtotal > 0 && dto.Subtotal < FreeShippingMinSubtotal)
        {
            dto.ShippingFee = ShippingFee;
        }

        dto.Total = dto.Subtotal - dto.Discount + dto.ShippingFee;

        return dto;
    }
}

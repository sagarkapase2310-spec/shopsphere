using Microsoft.EntityFrameworkCore;

namespace ShopSphere.Ordering;

// Same cart rules as the monolith.
// The only difference: the cart table has only ProductId + Quantity.
// Name, price, image and stock come from the Catalog service (CatalogClient, HTTP call).
public class CartService
{
    // ----- Price rules (simple, fixed for now) -----
    // Discount: 5% off when the subtotal is ₹10,000 or more.
    private const decimal DiscountMinSubtotal = 10000m;
    private const decimal DiscountPercent = 5m;

    // Shipping: free when the subtotal is ₹999 or more, otherwise ₹49.
    private const decimal FreeShippingMinSubtotal = 999m;
    private const decimal ShippingFee = 49m;

    private const int MaxQuantityPerItem = 10;

    private readonly OrderDbContext _dbContext;
    private readonly CatalogClient _catalogClient;

    public CartService(OrderDbContext dbContext, CatalogClient catalogClient)
    {
        _dbContext = dbContext;
        _catalogClient = catalogClient;
    }

    // ---------------- GET CART ----------------
    public async Task<CartDto> GetCartAsync(int userId)
    {
        var cart = await LoadCartAsync(userId);
        return await BuildCartDtoAsync(cart);
    }

    // ---------------- ADD ITEM ----------------
    // email + name come from the JWT (we keep a copy for the "abandoned cart" email).
    public async Task<ServiceResult<CartDto>> AddItemAsync(int userId, string email, string name, AddCartItemRequest request)
    {
        // Ask the Catalog service about this product.
        var product = await _catalogClient.GetProductAsync(request.ProductId);
        if (product == null || !product.IsActive || product.IsDeleted)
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

        cart.CustomerEmail = email;
        cart.CustomerName = name;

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

        return ServiceResult<CartDto>.Success(await BuildCartDtoAsync(cart));
    }

    // ---------------- UPDATE QUANTITY ----------------
    public async Task<ServiceResult<CartDto>> UpdateItemAsync(int userId, int itemId, UpdateCartItemRequest request)
    {
        var cart = await LoadCartAsync(userId);

        // The item must be in THIS user's cart (a user cannot change someone else's cart).
        var item = cart?.Items.FirstOrDefault(i => i.Id == itemId);
        if (cart == null || item == null)
        {
            return ServiceResult<CartDto>.Failure("Cart item not found.");
        }

        var product = await _catalogClient.GetProductAsync(item.ProductId);
        if (product == null || !product.IsActive || product.IsDeleted)
        {
            return ServiceResult<CartDto>.Failure("This product is not available any more. Please remove it.");
        }

        if (request.Quantity > product.StockQuantity)
        {
            return ServiceResult<CartDto>.Failure(GetStockMessage(product.StockQuantity));
        }

        item.Quantity = request.Quantity;
        await _dbContext.SaveChangesAsync();

        return ServiceResult<CartDto>.Success(await BuildCartDtoAsync(cart));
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

        return ServiceResult<CartDto>.Success(await BuildCartDtoAsync(cart));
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

        return await BuildCartDtoAsync(cart);
    }

    // ---------------- HELPERS ----------------

    private async Task<Cart?> LoadCartAsync(int userId)
    {
        return await _dbContext.Carts
            .Include(c => c.Items)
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
    private async Task<CartDto> BuildCartDtoAsync(Cart? cart)
    {
        var dto = new CartDto();

        if (cart == null || cart.Items.Count == 0)
        {
            return dto; // empty cart
        }

        // ONE HTTP call for all products of the cart (not one call per item).
        var productIds = cart.Items.Select(i => i.ProductId).ToList();
        var products = await _catalogClient.GetProductsAsync(productIds);

        foreach (var item in cart.Items.OrderBy(i => i.Id))
        {
            var product = products.FirstOrDefault(p => p.Id == item.ProductId);

            var itemDto = new CartItemDto
            {
                ItemId = item.Id,
                ProductId = item.ProductId,
                ProductName = product?.Name ?? "Unknown product",
                Sku = product?.Sku ?? string.Empty,
                ImageUrl = product?.MainImageUrl,
                UnitPrice = product?.Price ?? 0,        // price from the Catalog service, not from the user
                Quantity = item.Quantity,
                LineTotal = (product?.Price ?? 0) * item.Quantity,
                AvailableStock = product?.StockQuantity ?? 0,
                IsAvailable = true
            };

            // Check the item is still OK to buy.
            if (product == null || !product.IsActive || product.IsDeleted)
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

using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using ShopSphere.Application.Common;
using ShopSphere.Application.DTOs.Catalog;
using ShopSphere.Application.Interfaces;
using ShopSphere.Domain.Entities;
using ShopSphere.Domain.Enums;
using ShopSphere.Infrastructure.Persistence;

namespace ShopSphere.Infrastructure.Services;

public class ProductService : IProductService
{
    private const int MaxPageSize = 50;
    private const long MaxImageSize = 2 * 1024 * 1024; // 2 MB
    private static readonly string[] AllowedImageExtensions = { ".jpg", ".jpeg", ".png", ".webp" };

    private readonly AppDbContext _dbContext;
    private readonly IDistributedCache _cache;
    private readonly IFileStorageService _fileStorage;

    public ProductService(AppDbContext dbContext, IDistributedCache cache, IFileStorageService fileStorage)
    {
        _dbContext = dbContext;
        _cache = cache;
        _fileStorage = fileStorage;
    }

    // ---------------- LIST (search, filter, sort, pages) ----------------
    public async Task<PagedResult<ProductListItemDto>> GetProductsAsync(ProductQuery query, bool includeInactive)
    {
        // Keep page values in a safe range.
        int page = query.Page < 1 ? 1 : query.Page;
        int pageSize = query.PageSize < 1 ? 12 : Math.Min(query.PageSize, MaxPageSize);

        // ----- Phase 9: cache the CUSTOMER list for 60 seconds -----
        // The key has the catalog "version" + every filter, so each different URL has its own entry.
        string? cacheKey = null;
        if (!includeInactive)
        {
            string version = await CatalogCache.GetVersionAsync(_cache);
            cacheKey = $"products:list:{version}:{query.Search?.Trim().ToLower()}|{query.CategoryId}|{query.MinPrice}|{query.MaxPrice}|{query.SortBy}|{page}|{pageSize}";

            string? cachedJson = await _cache.GetStringAsync(cacheKey);
            if (cachedJson != null)
            {
                return JsonSerializer.Deserialize<PagedResult<ProductListItemDto>>(cachedJson)!;
            }
        }

        // Build the query step by step. Nothing runs in SQL until ToListAsync / CountAsync.
        IQueryable<Product> products = _dbContext.Products.AsNoTracking();

        if (!includeInactive)
        {
            products = products.Where(p => p.IsActive);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            string search = query.Search.Trim();
            products = products.Where(p => p.Name.Contains(search) || p.Sku.Contains(search));
        }

        if (query.CategoryId != null)
        {
            // A parent category also shows the products of its subcategories.
            int categoryId = query.CategoryId.Value;
            products = products.Where(p => p.CategoryId == categoryId || p.Category.ParentCategoryId == categoryId);
        }

        if (query.MinPrice != null)
        {
            products = products.Where(p => p.Price >= query.MinPrice);
        }

        if (query.MaxPrice != null)
        {
            products = products.Where(p => p.Price <= query.MaxPrice);
        }

        // Sorting
        switch (query.SortBy)
        {
            case "price_asc":
                products = products.OrderBy(p => p.Price);
                break;
            case "price_desc":
                products = products.OrderByDescending(p => p.Price);
                break;
            case "name_asc":
                products = products.OrderBy(p => p.Name);
                break;
            default: // newest
                products = products.OrderByDescending(p => p.Id);
                break;
        }

        int totalCount = await products.CountAsync();

        // Skip / Take = pagination. Select = only the columns we need (DTO mapping in SQL).
        var items = await products
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(p => new ProductListItemDto
            {
                Id = p.Id,
                Name = p.Name,
                Sku = p.Sku,
                Price = p.Price,
                StockQuantity = p.StockQuantity,
                IsActive = p.IsActive,
                CategoryId = p.CategoryId,
                CategoryName = p.Category.Name,
                MainImageUrl = p.Images.Where(i => i.IsMain).Select(i => i.ImageUrl).FirstOrDefault()
            })
            .ToListAsync();

        var result = new PagedResult<ProductListItemDto>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize)
        };

        if (cacheKey != null)
        {
            await _cache.SetStringAsync(cacheKey, JsonSerializer.Serialize(result),
                new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(60) });
        }

        return result;
    }

    // ---------------- DETAILS ----------------
    public async Task<ProductDetailsDto?> GetByIdAsync(int id, bool includeInactive)
    {
        // Customers: try the cache first.
        if (!includeInactive)
        {
            string? cachedJson = await _cache.GetStringAsync(GetCacheKey(id));
            if (cachedJson != null)
            {
                return JsonSerializer.Deserialize<ProductDetailsDto>(cachedJson);
            }
        }

        var product = await LoadProductAsync(id, asNoTracking: true);
        if (product == null)
        {
            return null;
        }

        if (!includeInactive && !product.IsActive)
        {
            return null; // customers cannot see inactive products
        }

        var dto = ToDetailsDto(product);

        // Only active products go into the customer cache (10 minutes).
        if (product.IsActive)
        {
            await _cache.SetStringAsync(GetCacheKey(id), JsonSerializer.Serialize(dto),
                new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10) });
        }

        return dto;
    }

    // ---------------- CREATE ----------------
    public async Task<ServiceResult<ProductDetailsDto>> CreateAsync(ProductRequest request)
    {
        string? error = await CheckRulesAsync(request, currentId: null);
        if (error != null)
        {
            return ServiceResult<ProductDetailsDto>.Failure(error);
        }

        var product = new Product
        {
            Name = request.Name.Trim(),
            Description = request.Description,
            Sku = request.Sku.Trim(),
            Price = request.Price,
            StockQuantity = request.StockQuantity,
            IsActive = request.IsActive,
            CategoryId = request.CategoryId
        };

        _dbContext.Products.Add(product);
        await _dbContext.SaveChangesAsync();

        // Stock history: the first stock of a new product.
        if (product.StockQuantity > 0)
        {
            _dbContext.InventoryTransactions.Add(new InventoryTransaction
            {
                ProductId = product.Id,
                Type = InventoryTransactionType.InitialStock,
                QuantityChange = product.StockQuantity,
                StockAfter = product.StockQuantity,
                Note = "Stock when the product was created"
            });
            await _dbContext.SaveChangesAsync();
        }

        await CatalogCache.BumpVersionAsync(_cache); // a new product -> product lists changed

        return await GetResultAsync(product.Id);
    }

    // ---------------- UPDATE ----------------
    public async Task<ServiceResult<ProductDetailsDto>> UpdateAsync(int id, ProductRequest request)
    {
        var product = await _dbContext.Products.FindAsync(id);
        if (product == null)
        {
            return ServiceResult<ProductDetailsDto>.Failure("Product not found.");
        }

        string? error = await CheckRulesAsync(request, currentId: id);
        if (error != null)
        {
            return ServiceResult<ProductDetailsDto>.Failure(error);
        }

        // Optimistic concurrency:
        // Tell EF "this is the RowVersion I saw when I opened the edit page".
        // EF then runs: UPDATE Products SET ... WHERE Id = @id AND RowVersion = @oldRowVersion
        // If someone changed the row in the meantime, 0 rows are updated and EF throws an exception.
        if (!string.IsNullOrEmpty(request.RowVersion))
        {
            _dbContext.Entry(product).Property(p => p.RowVersion).OriginalValue = Convert.FromBase64String(request.RowVersion);
        }

        product.Name = request.Name.Trim();
        product.Description = request.Description;
        product.Sku = request.Sku.Trim();
        product.Price = request.Price;
        product.IsActive = request.IsActive;
        product.CategoryId = request.CategoryId;
        // Note: StockQuantity is NOT changed here. Use Inventory -> Adjust, so every change is recorded.

        try
        {
            await _dbContext.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return ServiceResult<ProductDetailsDto>.Failure(
                "This product was changed by someone else (or its stock changed) after you opened it. Please reload the page and try again.");
        }

        await _cache.RemoveAsync(GetCacheKey(id)); // old data in cache -> remove it
        await CatalogCache.BumpVersionAsync(_cache); // product lists changed too

        return await GetResultAsync(id);
    }

    // ---------------- SOFT DELETE ----------------
    public async Task<ServiceResult> DeleteAsync(int id)
    {
        var product = await _dbContext.Products.FindAsync(id);
        if (product == null)
        {
            return ServiceResult.Failure("Product not found.");
        }

        // Not a real DELETE. The global query filter will hide it from now on.
        product.IsDeleted = true;
        product.IsActive = false;

        await _dbContext.SaveChangesAsync();
        await _cache.RemoveAsync(GetCacheKey(id));
        await CatalogCache.BumpVersionAsync(_cache);

        return ServiceResult.Success();
    }

    // ---------------- IMAGES ----------------
    public async Task<ServiceResult<ProductDetailsDto>> AddImageAsync(int productId, Stream fileStream, string fileName, long fileSize)
    {
        var product = await LoadProductAsync(productId, asNoTracking: false);
        if (product == null)
        {
            return ServiceResult<ProductDetailsDto>.Failure("Product not found.");
        }

        string extension = Path.GetExtension(fileName).ToLowerInvariant();
        if (!AllowedImageExtensions.Contains(extension))
        {
            return ServiceResult<ProductDetailsDto>.Failure("Only .jpg, .jpeg, .png and .webp images are allowed.");
        }

        if (fileSize == 0 || fileSize > MaxImageSize)
        {
            return ServiceResult<ProductDetailsDto>.Failure("Image must be smaller than 2 MB.");
        }

        string imageUrl = await _fileStorage.SaveFileAsync(fileStream, fileName, "products");

        product.Images.Add(new ProductImage
        {
            ImageUrl = imageUrl,
            IsMain = product.Images.Count == 0 // the first image becomes the main image
        });

        await _dbContext.SaveChangesAsync();
        await _cache.RemoveAsync(GetCacheKey(productId));
        await CatalogCache.BumpVersionAsync(_cache);

        return await GetResultAsync(productId);
    }

    public async Task<ServiceResult<ProductDetailsDto>> DeleteImageAsync(int productId, int imageId)
    {
        var product = await LoadProductAsync(productId, asNoTracking: false);
        var image = product?.Images.FirstOrDefault(i => i.Id == imageId);
        if (product == null || image == null)
        {
            return ServiceResult<ProductDetailsDto>.Failure("Image not found.");
        }

        product.Images.Remove(image);
        _dbContext.ProductImages.Remove(image);

        // If we removed the main image, make the next image the main one.
        if (image.IsMain && product.Images.Count > 0)
        {
            product.Images[0].IsMain = true;
        }

        await _dbContext.SaveChangesAsync();
        await _fileStorage.DeleteFileAsync(image.ImageUrl);
        await _cache.RemoveAsync(GetCacheKey(productId));
        await CatalogCache.BumpVersionAsync(_cache);

        return await GetResultAsync(productId);
    }

    public async Task<ServiceResult<ProductDetailsDto>> SetMainImageAsync(int productId, int imageId)
    {
        var product = await LoadProductAsync(productId, asNoTracking: false);
        if (product == null || !product.Images.Any(i => i.Id == imageId))
        {
            return ServiceResult<ProductDetailsDto>.Failure("Image not found.");
        }

        foreach (var image in product.Images)
        {
            image.IsMain = image.Id == imageId;
        }

        await _dbContext.SaveChangesAsync();
        await _cache.RemoveAsync(GetCacheKey(productId));
        await CatalogCache.BumpVersionAsync(_cache);

        return await GetResultAsync(productId);
    }

    // ---------------- HELPERS ----------------

    private static string GetCacheKey(int productId)
    {
        return $"product:{productId}";
    }

    private async Task<Product?> LoadProductAsync(int id, bool asNoTracking)
    {
        IQueryable<Product> query = _dbContext.Products
            .Include(p => p.Category)
            .Include(p => p.Images);

        if (asNoTracking)
        {
            query = query.AsNoTracking();
        }

        return await query.FirstOrDefaultAsync(p => p.Id == id);
    }

    private async Task<ServiceResult<ProductDetailsDto>> GetResultAsync(int productId)
    {
        var product = await LoadProductAsync(productId, asNoTracking: true);
        return ServiceResult<ProductDetailsDto>.Success(ToDetailsDto(product!));
    }

    // Business rules that need the database. Returns an error message, or null if all is OK.
    private async Task<string?> CheckRulesAsync(ProductRequest request, int? currentId)
    {
        string sku = request.Sku.Trim();

        // IgnoreQueryFilters: also check deleted products, because the SKU index covers all rows.
        bool skuTaken = await _dbContext.Products
            .IgnoreQueryFilters()
            .AnyAsync(p => p.Sku == sku && p.Id != currentId);
        if (skuTaken)
        {
            return $"SKU '{sku}' is already used by another product.";
        }

        bool categoryExists = await _dbContext.Categories.AnyAsync(c => c.Id == request.CategoryId);
        if (!categoryExists)
        {
            return "Category not found.";
        }

        return null;
    }

    // Manual DTO mapping: entity -> DTO.
    private static ProductDetailsDto ToDetailsDto(Product product)
    {
        return new ProductDetailsDto
        {
            Id = product.Id,
            Name = product.Name,
            Description = product.Description,
            Sku = product.Sku,
            Price = product.Price,
            StockQuantity = product.StockQuantity,
            LowStockThreshold = product.LowStockThreshold,
            RowVersion = Convert.ToBase64String(product.RowVersion),
            IsActive = product.IsActive,
            CategoryId = product.CategoryId,
            CategoryName = product.Category.Name,
            CreatedAt = product.CreatedAt,
            UpdatedAt = product.UpdatedAt,
            Images = product.Images
                .OrderByDescending(i => i.IsMain)
                .ThenBy(i => i.Id)
                .Select(i => new ProductImageDto { Id = i.Id, ImageUrl = i.ImageUrl, IsMain = i.IsMain })
                .ToList()
        };
    }
}

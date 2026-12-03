namespace ShopSphere.Application.DTOs.Catalog;

// One row in the product list (small: no description, only the main image).
public class ProductListItemDto
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Sku { get; set; } = string.Empty;

    public decimal Price { get; set; }

    public int StockQuantity { get; set; }

    public bool IsActive { get; set; }

    public int CategoryId { get; set; }

    public string CategoryName { get; set; } = string.Empty;

    public string? MainImageUrl { get; set; }
}

// Full details of one product.
public class ProductDetailsDto
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    public string Sku { get; set; } = string.Empty;

    public decimal Price { get; set; }

    public int StockQuantity { get; set; }

    public bool IsActive { get; set; }

    public int CategoryId { get; set; }

    public string CategoryName { get; set; } = string.Empty;

    public int LowStockThreshold { get; set; }

    // Send this back when you update the product (optimistic concurrency).
    public string RowVersion { get; set; } = string.Empty;

    public List<ProductImageDto> Images { get; set; } = new();

    public DateTime CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }
}

public class ProductImageDto
{
    public int Id { get; set; }

    public string ImageUrl { get; set; } = string.Empty;

    public bool IsMain { get; set; }
}

// Used for both "create" and "update". Rules are in ProductRequestValidator.
public class ProductRequest
{
    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    public string Sku { get; set; } = string.Empty;

    public decimal Price { get; set; }

    // Used only when CREATING a product (first stock). On update it is ignored: use Inventory -> Adjust.
    public int StockQuantity { get; set; }

    public bool IsActive { get; set; } = true;

    public int CategoryId { get; set; }

    // Only for update: the RowVersion you got when you loaded the product.
    public string? RowVersion { get; set; }
}

// Values from the URL: /api/products?search=phone&categoryId=2&sortBy=price_asc&page=1
public class ProductQuery
{
    public string? Search { get; set; }

    public int? CategoryId { get; set; }

    public decimal? MinPrice { get; set; }

    public decimal? MaxPrice { get; set; }

    // newest (default), price_asc, price_desc, name_asc
    public string? SortBy { get; set; }

    public int Page { get; set; } = 1;

    public int PageSize { get; set; } = 12;
}

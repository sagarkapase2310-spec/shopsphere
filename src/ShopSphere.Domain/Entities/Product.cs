using ShopSphere.Domain.Common;

namespace ShopSphere.Domain.Entities;

public class Product : BaseEntity
{
    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    // Stock Keeping Unit: a unique product code, for example "MOB-SAM-001".
    public string Sku { get; set; } = string.Empty;

    public decimal Price { get; set; }

    // How many pieces we can still sell. Changed ONLY by InventoryService (so every change is recorded).
    public int StockQuantity { get; set; }

    // When the stock is at this number or lower, the product is "low stock".
    public int LowStockThreshold { get; set; } = 5;

    // RowVersion = a number SQL Server changes automatically on every UPDATE of this row.
    // EF uses it for "optimistic concurrency": if the row changed after we read it,
    // our save fails instead of silently overwriting someone else's change.
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    // Inactive products are hidden from customers, but admins can still see them.
    public bool IsActive { get; set; } = true;

    // Soft delete: we never really delete the row, we only mark it.
    // (Old orders will still need the product later.)
    public bool IsDeleted { get; set; }

    public int CategoryId { get; set; }

    public Category Category { get; set; } = null!;

    public List<ProductImage> Images { get; set; } = new();
}

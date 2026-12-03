using ShopSphere.Domain.Common;

namespace ShopSphere.Domain.Entities;

// One product line in an order.
// IMPORTANT: name, SKU and price are a COPY ("snapshot") from the time of purchase.
// If the admin changes the product price tomorrow, this old order does not change.
public class OrderItem : BaseEntity
{
    public int OrderId { get; set; }

    public Order Order { get; set; } = null!;

    // We keep the product id (to link to the product page), but we do NOT read the price from it.
    public int ProductId { get; set; }

    public string ProductName { get; set; } = string.Empty;

    public string Sku { get; set; } = string.Empty;

    public decimal UnitPrice { get; set; }

    public int Quantity { get; set; }

    public decimal LineTotal { get; set; }
}

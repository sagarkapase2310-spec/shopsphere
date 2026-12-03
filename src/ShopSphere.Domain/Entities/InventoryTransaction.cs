using ShopSphere.Domain.Common;
using ShopSphere.Domain.Enums;

namespace ShopSphere.Domain.Entities;

// One row for EVERY stock change. This is the stock history of a product.
// Example: Product 5, OrderPlaced, -2, stock after = 8, order 12
public class InventoryTransaction : BaseEntity
{
    public int ProductId { get; set; }

    public InventoryTransactionType Type { get; set; }

    // + = stock added, - = stock removed
    public int QuantityChange { get; set; }

    // The stock right after this change (handy for checking).
    public int StockAfter { get; set; }

    // Filled when the change came from an order.
    public int? OrderId { get; set; }

    public string? Note { get; set; }

    // Who did it. 0 = the system (for example the reservation expiry job).
    public int ChangedByUserId { get; set; }
}

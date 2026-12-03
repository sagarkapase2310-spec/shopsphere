using ShopSphere.Domain.Common;
using ShopSphere.Domain.Enums;

namespace ShopSphere.Domain.Entities;

// One row every time the order status changes. Used for "Track order".
public class OrderStatusHistory : BaseEntity
{
    public int OrderId { get; set; }

    public Order Order { get; set; } = null!;

    public OrderStatus Status { get; set; }

    public string? Note { get; set; }

    // Who made the change (customer, admin, support agent...).
    public int ChangedByUserId { get; set; }
}

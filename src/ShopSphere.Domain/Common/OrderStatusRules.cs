using ShopSphere.Domain.Enums;

namespace ShopSphere.Domain.Common;

// Which status can go to which status. Any other change is NOT allowed.
//
//   Pending ──► Confirmed ──► Processing ──► Shipped ──► Delivered
//      │            │             │                          │
//      ▼            ▼             ▼                          ▼
//   PaymentFailed Cancelled    Cancelled             ReturnRequested ──► Returned ──► Refunded
public static class OrderStatusRules
{
    private static readonly Dictionary<OrderStatus, OrderStatus[]> AllowedChanges = new()
    {
        { OrderStatus.Pending,         new[] { OrderStatus.Confirmed, OrderStatus.Cancelled, OrderStatus.PaymentFailed } },
        { OrderStatus.Confirmed,       new[] { OrderStatus.Processing, OrderStatus.Cancelled } },
        { OrderStatus.Processing,      new[] { OrderStatus.Shipped, OrderStatus.Cancelled } },
        { OrderStatus.Shipped,         new[] { OrderStatus.Delivered } },
        { OrderStatus.Delivered,       new[] { OrderStatus.ReturnRequested } },
        { OrderStatus.ReturnRequested, new[] { OrderStatus.Returned } },
        { OrderStatus.Returned,        new[] { OrderStatus.Refunded } }
        // Cancelled, PaymentFailed, Refunded = final, no more changes.
    };

    public static OrderStatus[] GetNextStatuses(OrderStatus current)
    {
        if (AllowedChanges.ContainsKey(current))
        {
            return AllowedChanges[current];
        }

        return Array.Empty<OrderStatus>();
    }

    public static bool CanChange(OrderStatus from, OrderStatus to)
    {
        return GetNextStatuses(from).Contains(to);
    }

    // A customer can cancel only before the order is being packed.
    public static bool CustomerCanCancel(OrderStatus current)
    {
        return current == OrderStatus.Pending || current == OrderStatus.Confirmed;
    }
}

namespace ShopSphere.Domain.Enums;

public enum NotificationType
{
    OrderPlaced,
    OrderConfirmed,
    OrderShipped,
    OrderDelivered,
    OrderCancelled,
    PasswordReset,
    LowStock,
    AbandonedCart
}

public enum NotificationStatus
{
    Pending,  // waiting in the queue
    Sent,     // email sent
    Failed    // last try failed (Hangfire may still retry)
}

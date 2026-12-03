namespace ShopSphere.Notifications;

public enum NotificationType
{
    OrderPlaced,
    OrderConfirmed,
    OrderShipped,
    OrderDelivered,
    OrderCancelled,
    PasswordReset,
    LowStock,
    Welcome,
    AbandonedCart
}

public enum NotificationStatus
{
    Pending,  // waiting in the queue
    Sent,     // email sent
    Failed    // last try failed (RabbitMQ may still retry it)
}

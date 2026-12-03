namespace ShopSphere.Notifications;

// Listens to RabbitMQ queue "notification-service".
// This service only LISTENS. It never publishes events.
//
// Notice: Identity, Order and Catalog do not know this service exists.
// To add (for example) an SMS service later, we only create a new queue bound to the same events.
// No other service changes. That is "loose coupling".
public class NotificationConsumer : RabbitMqConsumer
{
    public NotificationConsumer(RabbitMqConnection rabbitMq, IServiceProvider serviceProvider, ILogger<NotificationConsumer> logger)
        : base(rabbitMq, serviceProvider, logger)
    {
    }

    protected override string QueueName => "notification-service";

    protected override string[] RoutingKeys => new[]
    {
        ShopSphere.Contracts.RoutingKeys.UserRegistered,
        ShopSphere.Contracts.RoutingKeys.PasswordResetRequested,
        ShopSphere.Contracts.RoutingKeys.OrderStatusChanged,
        ShopSphere.Contracts.RoutingKeys.LowStock,
        ShopSphere.Contracts.RoutingKeys.CartAbandoned
    };

    protected override async Task HandleAsync(string routingKey, Guid messageId, string json, IServiceProvider services)
    {
        var notificationService = services.GetRequiredService<NotificationService>();

        EmailToSend? email = null;

        switch (routingKey)
        {
            case ShopSphere.Contracts.RoutingKeys.UserRegistered:
                email = notificationService.BuildWelcomeEmail(Read<UserRegisteredEvent>(json));
                break;

            case ShopSphere.Contracts.RoutingKeys.PasswordResetRequested:
                email = notificationService.BuildPasswordResetEmail(Read<PasswordResetRequestedEvent>(json));
                break;

            case ShopSphere.Contracts.RoutingKeys.OrderStatusChanged:
                email = notificationService.BuildOrderEmail(Read<OrderStatusChangedEvent>(json));
                break;

            case ShopSphere.Contracts.RoutingKeys.LowStock:
                email = notificationService.BuildLowStockEmail(Read<LowStockEvent>(json));
                break;

            case ShopSphere.Contracts.RoutingKeys.CartAbandoned:
                email = notificationService.BuildCartReminderEmail(Read<CartAbandonedEvent>(json));
                break;
        }

        if (email == null)
        {
            return; // this event does not need an email
        }

        // Throws if the email server fails -> RabbitMqConsumer sends the message to the retry queue.
        // The Notifications table (unique EventId) is our duplicate check, so no ProcessedMessages table is needed here.
        await notificationService.SaveAndSendAsync(messageId, email);
    }
}

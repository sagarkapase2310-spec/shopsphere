using Microsoft.EntityFrameworkCore;

namespace ShopSphere.Payments;

// Listens to RabbitMQ queue "payment-service".
//   order.status-changed to Delivered -> a Cash on Delivery payment is now paid (the cash was collected).
public class OrderEventsConsumer : RabbitMqConsumer
{
    public OrderEventsConsumer(RabbitMqConnection rabbitMq, IServiceProvider serviceProvider, ILogger<OrderEventsConsumer> logger)
        : base(rabbitMq, serviceProvider, logger)
    {
    }

    protected override string QueueName => "payment-service";

    protected override string[] RoutingKeys => new[] { ShopSphere.Contracts.RoutingKeys.OrderStatusChanged };

    protected override async Task HandleAsync(string routingKey, Guid messageId, string json, IServiceProvider services)
    {
        var dbContext = services.GetRequiredService<PaymentDbContext>();
        var paymentService = services.GetRequiredService<PaymentService>();

        if (await dbContext.ProcessedMessages.AnyAsync(m => m.MessageId == messageId))
        {
            return; // duplicate
        }

        dbContext.ProcessedMessages.Add(new ProcessedMessage { MessageId = messageId, RoutingKey = routingKey });

        var statusEvent = Read<OrderStatusChangedEvent>(json);
        if (statusEvent.NewStatus == "Delivered")
        {
            await paymentService.MarkCashCollectedAsync(statusEvent.OrderId);
        }

        await dbContext.SaveChangesAsync();
    }
}

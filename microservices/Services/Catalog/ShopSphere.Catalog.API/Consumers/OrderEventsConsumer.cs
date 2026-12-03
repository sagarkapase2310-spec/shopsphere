using Microsoft.EntityFrameworkCore;

namespace ShopSphere.Catalog;

// Listens to RabbitMQ queue "catalog-service".
//
//   order.placed          -> reserve the stock (saga step 2)  -> publish stock-reserved / stock-reservation-failed
//   order.status-changed  -> Cancelled or PaymentFailed: give the stock back (compensation)
public class OrderEventsConsumer : RabbitMqConsumer
{
    public OrderEventsConsumer(RabbitMqConnection rabbitMq, IServiceProvider serviceProvider, ILogger<OrderEventsConsumer> logger)
        : base(rabbitMq, serviceProvider, logger)
    {
    }

    protected override string QueueName => "catalog-service";

    protected override string[] RoutingKeys => new[]
    {
        ShopSphere.Contracts.RoutingKeys.OrderPlaced,
        ShopSphere.Contracts.RoutingKeys.OrderStatusChanged
    };

    protected override async Task HandleAsync(string routingKey, Guid messageId, string json, IServiceProvider services)
    {
        var dbContext = services.GetRequiredService<CatalogDbContext>();
        var inventoryService = services.GetRequiredService<InventoryService>();

        // Inbox check: did we already handle this exact message?
        if (await dbContext.ProcessedMessages.AnyAsync(m => m.MessageId == messageId))
        {
            Logger.LogInformation("Message {MessageId} was already handled. Skipped.", messageId);
            return;
        }

        // Mark the message as processed. It is saved TOGETHER with the work below
        // (the service method calls SaveChanges on the same DbContext = one transaction).
        dbContext.ProcessedMessages.Add(new ProcessedMessage { MessageId = messageId, RoutingKey = routingKey });

        if (routingKey == ShopSphere.Contracts.RoutingKeys.OrderPlaced)
        {
            var orderEvent = Read<OrderPlacedEvent>(json);
            await inventoryService.ReserveStockForOrderAsync(orderEvent);
        }
        else if (routingKey == ShopSphere.Contracts.RoutingKeys.OrderStatusChanged)
        {
            var statusEvent = Read<OrderStatusChangedEvent>(json);

            if (statusEvent.NewStatus == "Cancelled" || statusEvent.NewStatus == "PaymentFailed")
            {
                await inventoryService.ReleaseStockForOrderAsync(statusEvent.OrderId, statusEvent.OrderNumber,
                    statusEvent.NewStatus, statusEvent.ChangedByUserId);
            }
            // Other statuses (Confirmed, Shipped...) do not change the stock.
        }

        // Save the "processed" marker (if the work above did not save it already).
        await dbContext.SaveChangesAsync();
    }
}

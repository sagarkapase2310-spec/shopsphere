using Microsoft.EntityFrameworkCore;

namespace ShopSphere.Ordering;

// Listens to RabbitMQ queue "order-service": the ANSWERS of the other services in the order saga.
//
//   catalog.stock-reserved            -> StockStatus = Reserved (customer can pay)
//   catalog.stock-reservation-failed  -> order Cancelled
//   payment.cod-selected              -> order Confirmed
//   payment.succeeded                 -> order Confirmed
//   payment.failed                    -> note in the order history (order stays Pending)
//   payment.refunded                  -> Returned -> Refunded
public class OrderSagaConsumer : RabbitMqConsumer
{
    public OrderSagaConsumer(RabbitMqConnection rabbitMq, IServiceProvider serviceProvider, ILogger<OrderSagaConsumer> logger)
        : base(rabbitMq, serviceProvider, logger)
    {
    }

    protected override string QueueName => "order-service";

    protected override string[] RoutingKeys => new[]
    {
        ShopSphere.Contracts.RoutingKeys.StockReserved,
        ShopSphere.Contracts.RoutingKeys.StockReservationFailed,
        ShopSphere.Contracts.RoutingKeys.CashOnDeliverySelected,
        ShopSphere.Contracts.RoutingKeys.PaymentSucceeded,
        ShopSphere.Contracts.RoutingKeys.PaymentFailed,
        ShopSphere.Contracts.RoutingKeys.PaymentRefunded
    };

    protected override async Task HandleAsync(string routingKey, Guid messageId, string json, IServiceProvider services)
    {
        var dbContext = services.GetRequiredService<OrderDbContext>();
        var orderService = services.GetRequiredService<OrderService>();

        // Inbox check: same message twice -> do nothing the second time.
        if (await dbContext.ProcessedMessages.AnyAsync(m => m.MessageId == messageId))
        {
            Logger.LogInformation("Message {MessageId} was already handled. Skipped.", messageId);
            return;
        }

        // Mark the message as processed. It is saved TOGETHER with the work below
        // (the service method calls SaveChanges on the same DbContext = one transaction).
        dbContext.ProcessedMessages.Add(new ProcessedMessage { MessageId = messageId, RoutingKey = routingKey });

        switch (routingKey)
        {
            case ShopSphere.Contracts.RoutingKeys.StockReserved:
                var reserved = Read<StockReservedEvent>(json);
                await orderService.MarkStockReservedAsync(reserved.OrderId);
                break;

            case ShopSphere.Contracts.RoutingKeys.StockReservationFailed:
                var failed = Read<StockReservationFailedEvent>(json);
                await orderService.MarkStockFailedAsync(failed.OrderId, failed.Reason);
                break;

            case ShopSphere.Contracts.RoutingKeys.CashOnDeliverySelected:
                var cod = Read<CashOnDeliverySelectedEvent>(json);
                await orderService.ConfirmByPaymentAsync(cod.OrderId, "Cash on Delivery selected");
                break;

            case ShopSphere.Contracts.RoutingKeys.PaymentSucceeded:
                var paid = Read<PaymentSucceededEvent>(json);
                await orderService.ConfirmByPaymentAsync(paid.OrderId, "Online payment received");
                break;

            case ShopSphere.Contracts.RoutingKeys.PaymentFailed:
                var paymentFailed = Read<PaymentFailedEvent>(json);
                await orderService.AddPaymentFailedNoteAsync(paymentFailed.OrderId, paymentFailed.Reason);
                break;

            case ShopSphere.Contracts.RoutingKeys.PaymentRefunded:
                var refunded = Read<PaymentRefundedEvent>(json);
                await orderService.MarkRefundedAsync(refunded.OrderId, refunded.RefundedByUserId);
                break;
        }

        // Save the "processed" marker (if the work above did not save it already).
        await dbContext.SaveChangesAsync();
    }
}

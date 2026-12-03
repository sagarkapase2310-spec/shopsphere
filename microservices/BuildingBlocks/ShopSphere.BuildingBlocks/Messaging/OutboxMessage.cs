using System.Text.Json;

namespace ShopSphere.BuildingBlocks;

// THE OUTBOX PATTERN
// -------------------
// Problem: we save an order in SQL AND we want to send "order.placed" to RabbitMQ.
//   - If we save first and the app crashes before sending -> the event is lost.
//   - If we send first and the SQL save fails -> other services act on an order that does not exist.
//
// Solution: we do NOT send to RabbitMQ directly. We save the event as a row in our OWN database,
// in the SAME transaction as the order. Both are saved, or nothing is saved.
// Then a background worker (OutboxPublisher) reads the new rows and sends them to RabbitMQ.
public class OutboxMessage
{
    // Also used as the RabbitMQ "MessageId". Receivers use it to ignore duplicates.
    public Guid Id { get; set; } = Guid.NewGuid();

    // Example: "order.placed"
    public string RoutingKey { get; set; } = string.Empty;

    // The event as JSON.
    public string Payload { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // null = not sent yet.
    public DateTime? SentAt { get; set; }

    public int Attempts { get; set; }

    public string? LastError { get; set; }

    // Helper: OutboxMessage.Create(RoutingKeys.OrderPlaced, new OrderPlacedEvent { ... })
    public static OutboxMessage Create(string routingKey, object eventObject)
    {
        return new OutboxMessage
        {
            RoutingKey = routingKey,
            Payload = JsonSerializer.Serialize(eventObject)
        };
    }
}

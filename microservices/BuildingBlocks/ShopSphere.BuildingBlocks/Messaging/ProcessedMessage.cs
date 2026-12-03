namespace ShopSphere.BuildingBlocks;

// THE INBOX (duplicate check) PATTERN
// ------------------------------------
// RabbitMQ promises "at least once": the same message CAN arrive twice
// (for example the service crashed after doing the work but before saying "ack").
// So every receiver saves the MessageId of each message it handled.
// If the same MessageId comes again -> we skip it.
public class ProcessedMessage
{
    public Guid MessageId { get; set; }

    public string RoutingKey { get; set; } = string.Empty;

    public DateTime ProcessedAt { get; set; } = DateTime.UtcNow;
}

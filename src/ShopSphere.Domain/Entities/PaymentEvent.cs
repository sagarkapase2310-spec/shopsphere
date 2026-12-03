using ShopSphere.Domain.Common;

namespace ShopSphere.Domain.Entities;

// One row for every webhook the gateway sends us.
// EventId is UNIQUE: if the gateway sends the same event twice, we see it and do nothing the second time.
public class PaymentEvent : BaseEntity
{
    public string EventId { get; set; } = string.Empty;

    public string EventType { get; set; } = string.Empty;

    public string? GatewayOrderId { get; set; }

    // The full JSON body, kept for checking problems later.
    public string Payload { get; set; } = string.Empty;
}

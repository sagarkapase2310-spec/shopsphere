
namespace ShopSphere.Payments;

// One payment try for an order. An order can have more than one try
// (for example: first online payment failed, then the customer chose Cash on Delivery).
// We NEVER store card details here. The gateway handles cards.
public class Payment : BaseEntity
{
    public int OrderId { get; set; }


    // MICROSERVICES: no link to the Order table (orders are in the Order database).
    // We keep a copy of the owner, so we can check "is this your payment?" without an HTTP call.
    public int UserId { get; set; }

    public PaymentMethod Method { get; set; }

    public PaymentStatus Status { get; set; } = PaymentStatus.Pending;

    public decimal Amount { get; set; }

    // Id the gateway gives us when we start an online payment.
    public string? GatewayOrderId { get; set; }

    // Id the gateway gives us when the money is received.
    public string? GatewayPaymentId { get; set; }

    // Id the gateway gives us when we refund.
    public string? GatewayRefundId { get; set; }

    public string? FailureReason { get; set; }

    public DateTime? PaidAt { get; set; }

    public DateTime? RefundedAt { get; set; }
}

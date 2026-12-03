namespace ShopSphere.Application.Interfaces;

// The payment gateway (Razorpay, Stripe, ...).
// Our code only talks to this interface. To use a real gateway later,
// write a new class (for example RazorpayGateway) and change ONE line in DependencyInjection.cs.
public interface IPaymentGateway
{
    // Tell the gateway "a customer wants to pay this amount". Returns the gateway's order id.
    Task<string> CreatePaymentOrderAsync(decimal amount, string receipt);

    // Ask the gateway what happened to a payment (used for reconciliation).
    Task<GatewayPaymentStatus> GetPaymentStatusAsync(string gatewayOrderId);

    // Give the money back. Returns the gateway's refund id.
    Task<string> RefundAsync(string gatewayPaymentId, decimal amount);
}

public class GatewayPaymentStatus
{
    // "created", "captured" or "failed"
    public string Status { get; set; } = string.Empty;

    public string? GatewayPaymentId { get; set; }

    public decimal Amount { get; set; }
}

using System.ComponentModel.DataAnnotations;

namespace ShopSphere.Application.DTOs.Payments;

// ---------- Requests ----------

public class InitiatePaymentRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Order is required.")]
    public int OrderId { get; set; }

    // "CashOnDelivery" or "Online"
    [Required(ErrorMessage = "Payment method is required.")]
    public string Method { get; set; } = string.Empty;
}

// Used only by the test gateway page (the "fake bank").
public class SimulatePaymentRequest
{
    [Required]
    public string GatewayOrderId { get; set; } = string.Empty;

    // true = customer paid, false = payment failed
    public bool Success { get; set; }
}

// ---------- Responses ----------

public class PaymentDto
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public string Method { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string? GatewayOrderId { get; set; }
    public string? GatewayPaymentId { get; set; }
    public string? GatewayRefundId { get; set; }
    public string? FailureReason { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? PaidAt { get; set; }
    public DateTime? RefundedAt { get; set; }
}

// The JSON body of a webhook call from the gateway.
public class PaymentWebhookPayload
{
    public string EventId { get; set; } = string.Empty;

    // "payment.captured" or "payment.failed"
    public string EventType { get; set; } = string.Empty;

    public string GatewayOrderId { get; set; } = string.Empty;

    public string? GatewayPaymentId { get; set; }

    public decimal Amount { get; set; }

    public string? FailureReason { get; set; }
}

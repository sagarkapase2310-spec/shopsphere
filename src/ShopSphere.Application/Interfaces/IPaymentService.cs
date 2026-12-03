using ShopSphere.Application.Common;
using ShopSphere.Application.DTOs.Payments;

namespace ShopSphere.Application.Interfaces;

public interface IPaymentService
{
    // Customer starts a payment (Cash on Delivery or Online).
    Task<ServiceResult<PaymentDto>> InitiateAsync(int userId, InitiatePaymentRequest request);

    // All payment tries of one order (owner or staff).
    Task<List<PaymentDto>?> GetOrderPaymentsAsync(int orderId, int userId, bool isStaff);

    // The gateway calls us. rawBody + signature are checked first.
    Task<ServiceResult> ProcessWebhookAsync(string rawBody, string? signature);

    // Test gateway only: the customer clicked "Pay" or "Fail" on the fake bank page.
    Task<ServiceResult> SimulateGatewayAsync(int userId, SimulatePaymentRequest request);

    // Staff: ask the gateway and fix our record if a webhook was lost.
    Task<ServiceResult<PaymentDto>> VerifyWithGatewayAsync(int paymentId);

    // Admin: refund a paid online payment.
    Task<ServiceResult<PaymentDto>> RefundAsync(int paymentId, int adminUserId);
}

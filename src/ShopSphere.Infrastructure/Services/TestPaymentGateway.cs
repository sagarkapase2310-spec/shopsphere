using System.Collections.Concurrent;
using ShopSphere.Application.Interfaces;

namespace ShopSphere.Infrastructure.Services;

// A pretend payment gateway for development and testing.
// It behaves like Razorpay/Stripe test mode, but everything stays inside our API.
// It keeps its data in memory, so it is reset when the API restarts.
//
// It is registered as a SINGLETON (one object for the whole app), so the memory is shared.
public class TestPaymentGateway : IPaymentGateway
{
    // gatewayOrderId -> payment info.
    // ConcurrentDictionary = a Dictionary that is safe when many requests use it at the same time.
    private readonly ConcurrentDictionary<string, GatewayPaymentStatus> _payments = new();

    public Task<string> CreatePaymentOrderAsync(decimal amount, string receipt)
    {
        string gatewayOrderId = "test_order_" + Guid.NewGuid().ToString("N").Substring(0, 14);

        _payments[gatewayOrderId] = new GatewayPaymentStatus
        {
            Status = "created",
            Amount = amount
        };

        return Task.FromResult(gatewayOrderId);
    }

    public Task<GatewayPaymentStatus> GetPaymentStatusAsync(string gatewayOrderId)
    {
        if (_payments.TryGetValue(gatewayOrderId, out var info))
        {
            return Task.FromResult(info);
        }

        // Unknown (for example the API was restarted).
        return Task.FromResult(new GatewayPaymentStatus { Status = "unknown" });
    }

    public Task<string> RefundAsync(string gatewayPaymentId, decimal amount)
    {
        string refundId = "test_refund_" + Guid.NewGuid().ToString("N").Substring(0, 14);
        return Task.FromResult(refundId);
    }

    // ----- Only for the test gateway: the customer pressed "Pay" or "Fail" -----
    public GatewayPaymentStatus? CompletePayment(string gatewayOrderId, bool success)
    {
        if (!_payments.TryGetValue(gatewayOrderId, out var info))
        {
            return null;
        }

        if (success)
        {
            info.Status = "captured";
            info.GatewayPaymentId = "test_pay_" + Guid.NewGuid().ToString("N").Substring(0, 14);
        }
        else
        {
            info.Status = "failed";
        }

        return info;
    }
}

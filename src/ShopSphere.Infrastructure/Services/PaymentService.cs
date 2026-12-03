using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ShopSphere.Application.Common;
using ShopSphere.Application.DTOs.Payments;
using ShopSphere.Application.Interfaces;
using ShopSphere.Domain.Common;
using ShopSphere.Domain.Entities;
using ShopSphere.Domain.Enums;
using ShopSphere.Infrastructure.Persistence;
using ShopSphere.Infrastructure.Settings;

namespace ShopSphere.Infrastructure.Services;

public class PaymentService : IPaymentService
{
    private readonly AppDbContext _dbContext;
    private readonly IPaymentGateway _gateway;
    private readonly TestPaymentGateway _testGateway;
    private readonly PaymentSettings _settings;
    private readonly INotificationService _notificationService;
    private readonly ILogger<PaymentService> _logger;

    public PaymentService(
        AppDbContext dbContext,
        IPaymentGateway gateway,
        TestPaymentGateway testGateway,
        IOptions<PaymentSettings> settings,
        INotificationService notificationService,
        ILogger<PaymentService> logger)
    {
        _dbContext = dbContext;
        _gateway = gateway;
        _testGateway = testGateway;
        _settings = settings.Value;
        _notificationService = notificationService;
        _logger = logger;
    }

    // =====================================================================
    // 1. START A PAYMENT (customer)
    // =====================================================================
    public async Task<ServiceResult<PaymentDto>> InitiateAsync(int userId, InitiatePaymentRequest request)
    {
        if (!Enum.TryParse<PaymentMethod>(request.Method, out var method))
        {
            return ServiceResult<PaymentDto>.Failure("Payment method must be 'CashOnDelivery' or 'Online'.");
        }

        var order = await _dbContext.Orders
            .Include(o => o.StatusHistory)
            .FirstOrDefaultAsync(o => o.Id == request.OrderId && o.UserId == userId);

        if (order == null)
        {
            return ServiceResult<PaymentDto>.Failure("Order not found.");
        }

        if (order.Status != OrderStatus.Pending)
        {
            return ServiceResult<PaymentDto>.Failure($"This order is '{order.Status}'. Only Pending orders can be paid.");
        }

        // Is there already a payment that is paid or waiting? Then do not start another one.
        var openPayment = await _dbContext.Payments
            .Where(p => p.OrderId == order.Id
                && (p.Status == PaymentStatus.Succeeded || (p.Status == PaymentStatus.Pending && p.Method == PaymentMethod.CashOnDelivery)))
            .FirstOrDefaultAsync();
        if (openPayment != null)
        {
            return ServiceResult<PaymentDto>.Failure("This order already has a payment.");
        }

        var payment = new Payment
        {
            OrderId = order.Id,
            Method = method,
            Status = PaymentStatus.Pending,
            Amount = order.Total   // amount always comes from the order in the database
        };

        if (method == PaymentMethod.CashOnDelivery)
        {
            // Cash on Delivery: confirm the order now. Money is collected when it is delivered.
            ChangeOrderStatus(order, OrderStatus.Confirmed, "Cash on Delivery selected", userId);
        }
        else
        {
            // Online: ask the gateway for a payment order id. The customer pays on the gateway page.
            payment.GatewayOrderId = await _gateway.CreatePaymentOrderAsync(order.Total, order.OrderNumber);
        }

        _dbContext.Payments.Add(payment);
        await _dbContext.SaveChangesAsync();

        _logger.LogInformation("Payment {PaymentId} started for order {OrderNumber} ({Method})", payment.Id, order.OrderNumber, method);

        if (method == PaymentMethod.CashOnDelivery)
        {
            await _notificationService.QueueOrderEmailAsync(order.Id, NotificationType.OrderConfirmed);
        }

        return ServiceResult<PaymentDto>.Success(ToDto(payment));
    }

    // =====================================================================
    // 2. READ PAYMENTS OF AN ORDER
    // =====================================================================
    public async Task<List<PaymentDto>?> GetOrderPaymentsAsync(int orderId, int userId, bool isStaff)
    {
        bool allowed = isStaff || await _dbContext.Orders.AnyAsync(o => o.Id == orderId && o.UserId == userId);
        if (!allowed)
        {
            return null;
        }

        var payments = await _dbContext.Payments
            .Where(p => p.OrderId == orderId)
            .OrderBy(p => p.Id)
            .ToListAsync();

        return payments.Select(ToDto).ToList();
    }

    // =====================================================================
    // 3. WEBHOOK (the gateway calls us)
    // =====================================================================
    public async Task<ServiceResult> ProcessWebhookAsync(string rawBody, string? signature)
    {
        // ---- Step 1: Check the signature ----
        // The gateway signs the body with our shared secret (HMAC-SHA256).
        // If someone fakes a webhook without the secret, the signature will not match.
        if (!IsSignatureValid(rawBody, signature))
        {
            _logger.LogWarning("Webhook with a wrong signature was rejected.");
            return ServiceResult.Failure("Invalid signature.");
        }

        var payload = JsonSerializer.Deserialize<PaymentWebhookPayload>(rawBody, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        if (payload == null || string.IsNullOrWhiteSpace(payload.EventId))
        {
            return ServiceResult.Failure("Invalid body.");
        }

        // ---- Step 2: Already processed? (gateways often send the same webhook more than once) ----
        bool alreadyDone = await _dbContext.PaymentEvents.AnyAsync(e => e.EventId == payload.EventId);
        if (alreadyDone)
        {
            _logger.LogInformation("Webhook event {EventId} was already processed. Ignored.", payload.EventId);
            return ServiceResult.Success();
        }

        // ---- Step 3: Save the event (the unique EventId index is our safety net) ----
        _dbContext.PaymentEvents.Add(new PaymentEvent
        {
            EventId = payload.EventId,
            EventType = payload.EventType,
            GatewayOrderId = payload.GatewayOrderId,
            Payload = rawBody
        });

        // ---- Step 4: Update the payment and the order ----
        var payment = await _dbContext.Payments
            .Include(p => p.Order)
                .ThenInclude(o => o.StatusHistory)
            .FirstOrDefaultAsync(p => p.GatewayOrderId == payload.GatewayOrderId);

        var orderStatusBefore = payment?.Order.Status;

        if (payment == null)
        {
            _logger.LogWarning("Webhook for unknown gateway order {GatewayOrderId}", payload.GatewayOrderId);
        }
        else if (payload.EventType == "payment.captured")
        {
            MarkPaymentSucceeded(payment, payload.GatewayPaymentId, payload.Amount);
        }
        else if (payload.EventType == "payment.failed")
        {
            MarkPaymentFailed(payment, payload.FailureReason);
        }

        try
        {
            await _dbContext.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // The same event came twice at the same moment. The other request already saved it.
            _logger.LogInformation("Webhook event {EventId} saved by another request. Ignored.", payload.EventId);
            return ServiceResult.Success();
        }

        // Saved -> if the order was confirmed just now, email the customer.
        if (payment != null && orderStatusBefore == OrderStatus.Pending && payment.Order.Status == OrderStatus.Confirmed)
        {
            await _notificationService.QueueOrderEmailAsync(payment.OrderId, NotificationType.OrderConfirmed);
        }

        return ServiceResult.Success();
    }

    // =====================================================================
    // 4. TEST GATEWAY: the customer pressed "Pay" or "Fail" on the fake bank page
    // =====================================================================
    public async Task<ServiceResult> SimulateGatewayAsync(int userId, SimulatePaymentRequest request)
    {
        // The payment must belong to this customer.
        var payment = await _dbContext.Payments
            .Include(p => p.Order)
            .FirstOrDefaultAsync(p => p.GatewayOrderId == request.GatewayOrderId && p.Order.UserId == userId);

        if (payment == null)
        {
            return ServiceResult.Failure("Payment not found.");
        }

        var gatewayResult = _testGateway.CompletePayment(request.GatewayOrderId, request.Success);
        if (gatewayResult == null)
        {
            return ServiceResult.Failure("The test gateway does not know this payment (maybe the API was restarted). Please start the payment again.");
        }

        // Now act like the real gateway: build the webhook body, sign it, and send it to our webhook code.
        var payload = new PaymentWebhookPayload
        {
            EventId = "evt_" + Guid.NewGuid().ToString("N"),
            EventType = request.Success ? "payment.captured" : "payment.failed",
            GatewayOrderId = request.GatewayOrderId,
            GatewayPaymentId = gatewayResult.GatewayPaymentId,
            Amount = gatewayResult.Amount,
            FailureReason = request.Success ? null : "Payment declined by the test bank"
        };

        string body = JsonSerializer.Serialize(payload);
        string signature = CreateSignature(body);

        return await ProcessWebhookAsync(body, signature);
    }

    // =====================================================================
    // 5. RECONCILIATION: ask the gateway (if a webhook was lost)
    // =====================================================================
    public async Task<ServiceResult<PaymentDto>> VerifyWithGatewayAsync(int paymentId)
    {
        var payment = await _dbContext.Payments
            .Include(p => p.Order)
                .ThenInclude(o => o.StatusHistory)
            .FirstOrDefaultAsync(p => p.Id == paymentId);

        if (payment == null || payment.GatewayOrderId == null)
        {
            return ServiceResult<PaymentDto>.Failure("Online payment not found.");
        }

        var gatewayStatus = await _gateway.GetPaymentStatusAsync(payment.GatewayOrderId);
        var orderStatusBefore = payment.Order.Status;

        if (payment.Status == PaymentStatus.Pending && gatewayStatus.Status == "captured")
        {
            _logger.LogWarning("Reconciliation: payment {PaymentId} was paid but we missed the webhook. Fixing it.", payment.Id);
            MarkPaymentSucceeded(payment, gatewayStatus.GatewayPaymentId, gatewayStatus.Amount);
        }
        else if (payment.Status == PaymentStatus.Pending && gatewayStatus.Status == "failed")
        {
            MarkPaymentFailed(payment, "Failed (found by reconciliation)");
        }

        await _dbContext.SaveChangesAsync();

        if (orderStatusBefore == OrderStatus.Pending && payment.Order.Status == OrderStatus.Confirmed)
        {
            await _notificationService.QueueOrderEmailAsync(payment.OrderId, NotificationType.OrderConfirmed);
        }

        return ServiceResult<PaymentDto>.Success(ToDto(payment));
    }

    // =====================================================================
    // 6. REFUND (admin)
    // =====================================================================
    public async Task<ServiceResult<PaymentDto>> RefundAsync(int paymentId, int adminUserId)
    {
        var payment = await _dbContext.Payments
            .Include(p => p.Order)
                .ThenInclude(o => o.StatusHistory)
            .FirstOrDefaultAsync(p => p.Id == paymentId);

        if (payment == null)
        {
            return ServiceResult<PaymentDto>.Failure("Payment not found.");
        }

        if (payment.Method != PaymentMethod.Online || payment.Status != PaymentStatus.Succeeded || payment.GatewayPaymentId == null)
        {
            return ServiceResult<PaymentDto>.Failure("Only a successful online payment can be refunded.");
        }

        var orderStatus = payment.Order.Status;
        if (orderStatus != OrderStatus.Cancelled && orderStatus != OrderStatus.Returned)
        {
            return ServiceResult<PaymentDto>.Failure("Refund is allowed only for Cancelled or Returned orders.");
        }

        // Ask the gateway to send the money back.
        payment.GatewayRefundId = await _gateway.RefundAsync(payment.GatewayPaymentId, payment.Amount);
        payment.Status = PaymentStatus.Refunded;
        payment.RefundedAt = DateTime.UtcNow;

        // Returned -> Refunded (a Cancelled order stays Cancelled).
        if (orderStatus == OrderStatus.Returned)
        {
            ChangeOrderStatus(payment.Order, OrderStatus.Refunded, "Money refunded", adminUserId);
        }
        else
        {
            payment.Order.StatusHistory.Add(new OrderStatusHistory
            {
                Status = payment.Order.Status,
                Note = "Money refunded",
                ChangedByUserId = adminUserId
            });
        }

        await _dbContext.SaveChangesAsync();

        _logger.LogInformation("Payment {PaymentId} refunded by admin {UserId}", payment.Id, adminUserId);

        return ServiceResult<PaymentDto>.Success(ToDto(payment));
    }

    // =====================================================================
    // HELPERS
    // =====================================================================

    private void MarkPaymentSucceeded(Payment payment, string? gatewayPaymentId, decimal paidAmount)
    {
        if (payment.Status == PaymentStatus.Succeeded)
        {
            return; // already done
        }

        // Reconciliation check: the gateway amount must be the same as our order amount.
        if (paidAmount != payment.Amount)
        {
            _logger.LogError("Amount mismatch for payment {PaymentId}: expected {Expected}, gateway says {Paid}",
                payment.Id, payment.Amount, paidAmount);
            payment.Status = PaymentStatus.Failed;
            payment.FailureReason = $"Amount mismatch: expected {payment.Amount}, received {paidAmount}. Needs manual check.";
            return;
        }

        payment.Status = PaymentStatus.Succeeded;
        payment.GatewayPaymentId = gatewayPaymentId;
        payment.PaidAt = DateTime.UtcNow;

        // The order is confirmed ONLY here, after the backend got the gateway's signed message.
        if (payment.Order.Status == OrderStatus.Pending)
        {
            ChangeOrderStatus(payment.Order, OrderStatus.Confirmed, "Online payment received", payment.Order.UserId);
        }
        else
        {
            // Example: the reservation time was over and the order was cancelled, then the money came.
            // The admin must refund it (refund is allowed for Cancelled orders).
            _logger.LogWarning("Payment {PaymentId} received for order {OrderNumber} that is already {Status}. Needs refund.",
                payment.Id, payment.Order.OrderNumber, payment.Order.Status);
        }

        _logger.LogInformation("Payment {PaymentId} succeeded. Order {OrderNumber} confirmed.", payment.Id, payment.Order.OrderNumber);
    }

    private void MarkPaymentFailed(Payment payment, string? reason)
    {
        if (payment.Status != PaymentStatus.Pending)
        {
            return; // do not change a finished payment
        }

        payment.Status = PaymentStatus.Failed;
        payment.FailureReason = reason ?? "Payment failed";

        // The order stays Pending, so the customer can try again or choose Cash on Delivery.
        _logger.LogInformation("Payment {PaymentId} failed: {Reason}", payment.Id, payment.FailureReason);
    }

    private static void ChangeOrderStatus(Order order, OrderStatus newStatus, string note, int userId)
    {
        if (!OrderStatusRules.CanChange(order.Status, newStatus))
        {
            return;
        }

        order.Status = newStatus;
        order.StatusHistory.Add(new OrderStatusHistory
        {
            Status = newStatus,
            Note = note,
            ChangedByUserId = userId
        });
    }

    // HMAC-SHA256 of the body with the shared secret, as a lowercase hex string.
    private string CreateSignature(string body)
    {
        byte[] key = Encoding.UTF8.GetBytes(_settings.WebhookSecret);
        byte[] hash = HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(body));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private bool IsSignatureValid(string body, string? signature)
    {
        if (string.IsNullOrWhiteSpace(_settings.WebhookSecret) || string.IsNullOrWhiteSpace(signature))
        {
            return false;
        }

        string expected = CreateSignature(body);

        // FixedTimeEquals compares in constant time, so an attacker cannot guess the signature by timing.
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(expected),
            Encoding.UTF8.GetBytes(signature.ToLowerInvariant()));
    }

    private static PaymentDto ToDto(Payment payment)
    {
        return new PaymentDto
        {
            Id = payment.Id,
            OrderId = payment.OrderId,
            Method = payment.Method.ToString(),
            Status = payment.Status.ToString(),
            Amount = payment.Amount,
            GatewayOrderId = payment.GatewayOrderId,
            GatewayPaymentId = payment.GatewayPaymentId,
            GatewayRefundId = payment.GatewayRefundId,
            FailureReason = payment.FailureReason,
            CreatedAt = payment.CreatedAt,
            PaidAt = payment.PaidAt,
            RefundedAt = payment.RefundedAt
        };
    }
}

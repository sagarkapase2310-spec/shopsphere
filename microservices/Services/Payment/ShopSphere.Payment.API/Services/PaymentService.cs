using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ShopSphere.Payments;

// Same payment rules as the monolith.
// Differences:
//   - Orders are in another database. We READ an order with an HTTP call (OrderClient).
//   - We never change an order ourselves. We PUBLISH an event (payment.succeeded, payment.cod-selected...)
//     and the Order service changes its own order.
public class PaymentService
{
    private readonly PaymentDbContext _dbContext;
    private readonly IPaymentGateway _gateway;
    private readonly TestPaymentGateway _testGateway;
    private readonly OrderClient _orderClient;
    private readonly PaymentSettings _settings;
    private readonly ILogger<PaymentService> _logger;

    public PaymentService(
        PaymentDbContext dbContext,
        IPaymentGateway gateway,
        TestPaymentGateway testGateway,
        OrderClient orderClient,
        IOptions<PaymentSettings> settings,
        ILogger<PaymentService> logger)
    {
        _dbContext = dbContext;
        _gateway = gateway;
        _testGateway = testGateway;
        _orderClient = orderClient;
        _settings = settings.Value;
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

        // Ask the Order service about the order (HTTP).
        var order = await _orderClient.GetOrderAsync(request.OrderId);
        if (order == null || order.UserId != userId)
        {
            return ServiceResult<PaymentDto>.Failure("Order not found.");
        }

        if (order.Status != "Pending")
        {
            return ServiceResult<PaymentDto>.Failure($"This order is '{order.Status}'. Only Pending orders can be paid.");
        }

        // MICROSERVICES: the stock is reserved a moment after the order is placed.
        if (order.StockStatus != "Reserved")
        {
            return ServiceResult<PaymentDto>.Failure("We are still checking the stock of this order. Please try again in a moment.");
        }

        // Is there already a payment that is paid or waiting? Then do not start another one.
        bool hasOpenPayment = await _dbContext.Payments
            .AnyAsync(p => p.OrderId == order.Id
                && (p.Status == PaymentStatus.Succeeded || (p.Status == PaymentStatus.Pending && p.Method == PaymentMethod.CashOnDelivery)));
        if (hasOpenPayment)
        {
            return ServiceResult<PaymentDto>.Failure("This order already has a payment.");
        }

        var payment = new Payment
        {
            OrderId = order.Id,
            UserId = userId,
            Method = method,
            Status = PaymentStatus.Pending,
            Amount = order.Total   // amount always comes from the order, never from the browser
        };

        if (method == PaymentMethod.Online)
        {
            // Online: ask the gateway for a payment order id. The customer pays on the gateway page.
            payment.GatewayOrderId = await _gateway.CreatePaymentOrderAsync(order.Total, order.OrderNumber);
        }

        _dbContext.Payments.Add(payment);
        await _dbContext.SaveChangesAsync();   // we need payment.Id for the event

        if (method == PaymentMethod.CashOnDelivery)
        {
            // Cash on Delivery: the Order service confirms the order when it gets this event.
            _dbContext.OutboxMessages.Add(OutboxMessage.Create(RoutingKeys.CashOnDeliverySelected, new CashOnDeliverySelectedEvent
            {
                OrderId = order.Id,
                PaymentId = payment.Id,
                UserId = userId
            }));
            await _dbContext.SaveChangesAsync();
        }

        _logger.LogInformation("Payment {PaymentId} started for order {OrderNumber} ({Method})", payment.Id, order.OrderNumber, method);

        return ServiceResult<PaymentDto>.Success(ToDto(payment));
    }

    // =====================================================================
    // 2. READ PAYMENTS OF AN ORDER
    // =====================================================================
    public async Task<List<PaymentDto>?> GetOrderPaymentsAsync(int orderId, int userId, bool isStaff)
    {
        if (!isStaff)
        {
            var order = await _orderClient.GetOrderAsync(orderId);
            if (order == null || order.UserId != userId)
            {
                return null;
            }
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
        // ---- Step 1: Check the signature (HMAC-SHA256 with our shared secret) ----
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

        // ---- Step 4: Update the payment + add the event for the Order service (same SaveChanges) ----
        var payment = await _dbContext.Payments.FirstOrDefaultAsync(p => p.GatewayOrderId == payload.GatewayOrderId);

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

        return ServiceResult.Success();
    }

    // =====================================================================
    // 4. TEST GATEWAY: the customer pressed "Pay" or "Fail" on the fake bank page
    // =====================================================================
    public async Task<ServiceResult> SimulateGatewayAsync(int userId, SimulatePaymentRequest request)
    {
        // The payment must belong to this customer.
        var payment = await _dbContext.Payments
            .FirstOrDefaultAsync(p => p.GatewayOrderId == request.GatewayOrderId && p.UserId == userId);

        if (payment == null)
        {
            return ServiceResult.Failure("Payment not found.");
        }

        var gatewayResult = _testGateway.CompletePayment(request.GatewayOrderId, request.Success);
        if (gatewayResult == null)
        {
            return ServiceResult.Failure("The test gateway does not know this payment (maybe the Payment service was restarted). Please start the payment again.");
        }

        // Act like the real gateway: build the webhook body, sign it, and send it to our webhook code.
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
        var payment = await _dbContext.Payments.FirstOrDefaultAsync(p => p.Id == paymentId);

        if (payment == null || payment.GatewayOrderId == null)
        {
            return ServiceResult<PaymentDto>.Failure("Online payment not found.");
        }

        var gatewayStatus = await _gateway.GetPaymentStatusAsync(payment.GatewayOrderId);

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

        return ServiceResult<PaymentDto>.Success(ToDto(payment));
    }

    // =====================================================================
    // 6. REFUND (admin)
    // =====================================================================
    public async Task<ServiceResult<PaymentDto>> RefundAsync(int paymentId, int adminUserId)
    {
        var payment = await _dbContext.Payments.FirstOrDefaultAsync(p => p.Id == paymentId);

        if (payment == null)
        {
            return ServiceResult<PaymentDto>.Failure("Payment not found.");
        }

        if (payment.Method != PaymentMethod.Online || payment.Status != PaymentStatus.Succeeded || payment.GatewayPaymentId == null)
        {
            return ServiceResult<PaymentDto>.Failure("Only a successful online payment can be refunded.");
        }

        var order = await _orderClient.GetOrderAsync(payment.OrderId);
        if (order == null || (order.Status != "Cancelled" && order.Status != "Returned"))
        {
            return ServiceResult<PaymentDto>.Failure("Refund is allowed only for Cancelled or Returned orders.");
        }

        // Ask the gateway to send the money back.
        payment.GatewayRefundId = await _gateway.RefundAsync(payment.GatewayPaymentId, payment.Amount);
        payment.Status = PaymentStatus.Refunded;
        payment.RefundedAt = DateTime.UtcNow;

        // The Order service changes Returned -> Refunded (or writes a note for a Cancelled order).
        _dbContext.OutboxMessages.Add(OutboxMessage.Create(RoutingKeys.PaymentRefunded, new PaymentRefundedEvent
        {
            OrderId = payment.OrderId,
            PaymentId = payment.Id,
            Amount = payment.Amount,
            RefundedByUserId = adminUserId
        }));

        await _dbContext.SaveChangesAsync();

        _logger.LogInformation("Payment {PaymentId} refunded by admin {UserId}", payment.Id, adminUserId);

        return ServiceResult<PaymentDto>.Success(ToDto(payment));
    }

    // =====================================================================
    // 7. CASH ON DELIVERY collected (called by OrderEventsConsumer when an order is Delivered)
    // =====================================================================
    public async Task MarkCashCollectedAsync(int orderId)
    {
        var codPayment = await _dbContext.Payments.FirstOrDefaultAsync(p =>
            p.OrderId == orderId && p.Method == PaymentMethod.CashOnDelivery && p.Status == PaymentStatus.Pending);

        if (codPayment != null)
        {
            codPayment.Status = PaymentStatus.Succeeded;
            codPayment.PaidAt = DateTime.UtcNow;
            _logger.LogInformation("Cash collected for order {OrderId} (payment {PaymentId}).", orderId, codPayment.Id);
        }

        await _dbContext.SaveChangesAsync();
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

        // Tell the Order service. It confirms the order (or writes "needs refund" if the order was already cancelled).
        _dbContext.OutboxMessages.Add(OutboxMessage.Create(RoutingKeys.PaymentSucceeded, new PaymentSucceededEvent
        {
            OrderId = payment.OrderId,
            PaymentId = payment.Id,
            Amount = payment.Amount,
            Method = payment.Method.ToString()
        }));

        _logger.LogInformation("Payment {PaymentId} succeeded for order {OrderId}.", payment.Id, payment.OrderId);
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
        _dbContext.OutboxMessages.Add(OutboxMessage.Create(RoutingKeys.PaymentFailed, new PaymentFailedEvent
        {
            OrderId = payment.OrderId,
            PaymentId = payment.Id,
            Reason = payment.FailureReason
        }));

        _logger.LogInformation("Payment {PaymentId} failed: {Reason}", payment.Id, payment.FailureReason);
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

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ShopSphere.Notifications;

// Turns events into emails and sends them.
//
// In the monolith: other code called NotificationService -> Hangfire job -> email (retry 3 times).
// Now: other services only publish events. We listen, build the email, save it, send it.
// If sending fails we throw an error -> our RabbitMQ consumer puts the message in the retry queue
// (10 seconds later we try again, max 3 retries, then the dead letter queue).
public class NotificationService
{
    private readonly NotificationDbContext _dbContext;
    private readonly IEmailService _emailService;
    private readonly EmailSettings _emailSettings;
    private readonly AppUrlSettings _appUrls;
    private readonly ILogger<NotificationService> _logger;

    public NotificationService(
        NotificationDbContext dbContext,
        IEmailService emailService,
        IOptions<EmailSettings> emailSettings,
        IOptions<AppUrlSettings> appUrls,
        ILogger<NotificationService> logger)
    {
        _dbContext = dbContext;
        _emailService = emailService;
        _emailSettings = emailSettings.Value;
        _appUrls = appUrls.Value;
        _logger = logger;
    }

    // =====================================================================
    // 1. EVENT -> EMAIL TEXT
    // =====================================================================

    public EmailToSend? BuildWelcomeEmail(UserRegisteredEvent e)
    {
        return new EmailToSend
        {
            Type = NotificationType.Welcome,
            UserId = e.UserId,
            ToEmail = e.Email,
            Subject = "Welcome to ShopSphere",
            Body = $"Hello {e.FirstName}, welcome to ShopSphere! Start shopping here: {_appUrls.FrontendBaseUrl}/products"
        };
    }

    public EmailToSend? BuildPasswordResetEmail(PasswordResetRequestedEvent e)
    {
        return new EmailToSend
        {
            Type = NotificationType.PasswordReset,
            UserId = e.UserId,
            ToEmail = e.Email,
            Subject = "Reset your ShopSphere password",
            Body = $"Click this link to reset your password (valid for 1 hour): {e.ResetLink}"
        };
    }

    public EmailToSend? BuildLowStockEmail(LowStockEvent e)
    {
        string subject = e.StockQuantity == 0
            ? $"OUT OF STOCK: {e.ProductName}"
            : $"Low stock: {e.ProductName} ({e.StockQuantity} left)";

        return new EmailToSend
        {
            Type = NotificationType.LowStock,
            UserId = null,
            ToEmail = _emailSettings.AdminAlertEmail,
            Subject = subject,
            Body = $"Product '{e.ProductName}' (SKU {e.Sku}) has {e.StockQuantity} left. " +
                   $"Low stock limit: {e.LowStockThreshold}. Please restock: {_appUrls.FrontendBaseUrl}/admin/inventory/{e.ProductId}"
        };
    }

    public EmailToSend? BuildCartReminderEmail(CartAbandonedEvent e)
    {
        string items = string.Join(", ", e.ProductNames);

        return new EmailToSend
        {
            Type = NotificationType.AbandonedCart,
            UserId = e.UserId,
            ToEmail = e.Email,
            Subject = "You left something in your cart",
            Body = $"Hello {e.CustomerName}, these items are still waiting for you: {items}. " +
                   $"Complete your order here: {_appUrls.FrontendBaseUrl}/cart"
        };
    }

    // Returns null when this status change does not need an email (for example Processing).
    public EmailToSend? BuildOrderEmail(OrderStatusChangedEvent e)
    {
        string orderLink = $"{_appUrls.FrontendBaseUrl}/orders/{e.OrderId}";
        string items = string.Join(", ", e.Items.Select(i => $"{i.Quantity} x {i.ProductName}"));
        string hello = $"Hello {e.CustomerName},";

        var email = new EmailToSend { UserId = e.UserId, ToEmail = e.CustomerEmail };

        if (e.OldStatus == "" && e.NewStatus == "Pending")
        {
            // A new order (the stock was reserved).
            email.Type = NotificationType.OrderPlaced;
            email.Subject = $"We received your order {e.OrderNumber}";
            email.Body = $"{hello} thank you for your order {e.OrderNumber}. Items: {items}. Total: ₹{e.Total:N2}. " +
                         $"Please complete the payment to confirm it. View your order: {orderLink}";
        }
        else if (e.NewStatus == "Confirmed")
        {
            email.Type = NotificationType.OrderConfirmed;
            email.Subject = $"Your order {e.OrderNumber} is confirmed";
            email.Body = $"{hello} your order {e.OrderNumber} is confirmed. Total: ₹{e.Total:N2}. " +
                         $"We will tell you when it is shipped. View your order: {orderLink}";
        }
        else if (e.NewStatus == "Shipped")
        {
            email.Type = NotificationType.OrderShipped;
            email.Subject = $"Your order {e.OrderNumber} has been shipped";
            email.Body = $"{hello} good news! Your order {e.OrderNumber} is on the way to {e.ShippingAddress}. Track it: {orderLink}";
        }
        else if (e.NewStatus == "Delivered")
        {
            email.Type = NotificationType.OrderDelivered;
            email.Subject = $"Your order {e.OrderNumber} was delivered";
            email.Body = $"{hello} your order {e.OrderNumber} was delivered. Thank you for shopping with ShopSphere!";
        }
        else if (e.NewStatus == "Cancelled" && e.OldStatus != "Cancelled")
        {
            email.Type = NotificationType.OrderCancelled;
            email.Subject = $"Your order {e.OrderNumber} was cancelled";
            email.Body = $"{hello} your order {e.OrderNumber} was cancelled ({e.Note}). " +
                         $"If you paid online, the refund will be processed. Details: {orderLink}";
        }
        else
        {
            return null; // no email for this change
        }

        return email;
    }

    // =====================================================================
    // 2. SAVE + SEND (called by the RabbitMQ consumer)
    // =====================================================================
    public async Task SaveAndSendAsync(Guid eventId, EmailToSend email)
    {
        // Same event again (duplicate or retry)? Use the row we already have.
        var notification = await _dbContext.Notifications.FirstOrDefaultAsync(n => n.EventId == eventId);

        if (notification == null)
        {
            notification = new Notification
            {
                EventId = eventId,
                UserId = email.UserId,
                ToEmail = email.ToEmail,
                Type = email.Type,
                Subject = email.Subject,
                Body = email.Body,
                Status = NotificationStatus.Pending
            };
            _dbContext.Notifications.Add(notification);
        }

        if (notification.Status == NotificationStatus.Sent)
        {
            return; // already sent, do not send twice
        }

        await SendAsync(notification);
    }

    // =====================================================================
    // 3. ADMIN PAGE
    // =====================================================================
    public async Task<PagedResult<NotificationDto>> GetNotificationsAsync(string? status, int page, int pageSize)
    {
        if (page < 1) page = 1;
        if (pageSize < 1 || pageSize > 50) pageSize = 20;

        var query = _dbContext.Notifications.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<NotificationStatus>(status, out var statusValue))
        {
            query = query.Where(n => n.Status == statusValue);
        }

        int totalCount = await query.CountAsync();

        var items = await query
            .OrderByDescending(n => n.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(n => new NotificationDto
            {
                Id = n.Id,
                UserId = n.UserId,
                ToEmail = n.ToEmail,
                Type = n.Type.ToString(),
                Subject = n.Subject,
                Body = n.Body,
                Status = n.Status.ToString(),
                Attempts = n.Attempts,
                LastError = n.LastError,
                CreatedAt = n.CreatedAt,
                SentAt = n.SentAt
            })
            .ToListAsync();

        return new PagedResult<NotificationDto>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize)
        };
    }

    // Admin pressed "Resend": try once more, right now.
    public async Task<ServiceResult> ResendAsync(int notificationId)
    {
        var notification = await _dbContext.Notifications.FindAsync(notificationId);
        if (notification == null)
        {
            return ServiceResult.Failure("Notification not found.");
        }

        if (notification.Status == NotificationStatus.Sent)
        {
            return ServiceResult.Failure("This email was already sent.");
        }

        try
        {
            await SendAsync(notification);
            return ServiceResult.Success();
        }
        catch (Exception ex)
        {
            return ServiceResult.Failure($"Sending failed again: {ex.Message}");
        }
    }

    // =====================================================================
    // HELPER
    // =====================================================================
    private async Task SendAsync(Notification notification)
    {
        notification.Attempts++;

        try
        {
            await _emailService.SendAsync(notification.ToEmail, notification.Subject, notification.Body);

            notification.Status = NotificationStatus.Sent;
            notification.SentAt = DateTime.UtcNow;
            notification.LastError = null;
            await _dbContext.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            // Save the error so the admin can see it, then throw again so RabbitMQ retries.
            notification.Status = NotificationStatus.Failed;
            notification.LastError = ex.Message.Length > 1000 ? ex.Message.Substring(0, 1000) : ex.Message;
            await _dbContext.SaveChangesAsync();

            _logger.LogWarning("Email {Id} to {To} failed (try {Attempt}): {Error}",
                notification.Id, notification.ToEmail, notification.Attempts, ex.Message);
            throw;
        }
    }
}

// The text of one email, before it is saved.
public class EmailToSend
{
    public NotificationType Type { get; set; }
    public int? UserId { get; set; }
    public string ToEmail { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
}

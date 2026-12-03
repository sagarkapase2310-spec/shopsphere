using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ShopSphere.Application.Common;
using ShopSphere.Application.DTOs.Notifications;
using ShopSphere.Application.Interfaces;
using ShopSphere.Domain.Entities;
using ShopSphere.Domain.Enums;
using ShopSphere.Infrastructure.BackgroundJobs;
using ShopSphere.Infrastructure.Persistence;
using ShopSphere.Infrastructure.Settings;

namespace ShopSphere.Infrastructure.Services;

public class NotificationService : INotificationService
{
    private readonly AppDbContext _dbContext;
    private readonly IBackgroundJobClient _backgroundJobs;
    private readonly EmailSettings _emailSettings;
    private readonly AppUrlSettings _appUrls;

    public NotificationService(
        AppDbContext dbContext,
        IBackgroundJobClient backgroundJobs,
        IOptions<EmailSettings> emailSettings,
        IOptions<AppUrlSettings> appUrls)
    {
        _dbContext = dbContext;
        _backgroundJobs = backgroundJobs;
        _emailSettings = emailSettings.Value;
        _appUrls = appUrls.Value;
    }

    // =====================================================================
    // THE QUEUE
    // =====================================================================
    public async Task QueueEmailAsync(NotificationType type, string toEmail, string subject, string body, int? userId)
    {
        // 1. Save the notification first (status Pending).
        var notification = new Notification
        {
            UserId = userId,
            ToEmail = toEmail,
            Type = type,
            Subject = subject,
            Body = body,
            Status = NotificationStatus.Pending
        };

        _dbContext.Notifications.Add(notification);
        await _dbContext.SaveChangesAsync();

        // 2. Ask Hangfire to send it in the background. This line returns at once.
        //    Hangfire saves the job in SQL Server; a worker thread picks it up and runs NotificationJob.SendAsync.
        _backgroundJobs.Enqueue<NotificationJob>(job => job.SendAsync(notification.Id));
    }

    // =====================================================================
    // READY-MADE EMAILS
    // =====================================================================
    public async Task QueueOrderEmailAsync(int orderId, NotificationType type)
    {
        var order = await _dbContext.Orders
            .AsNoTracking()
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == orderId);

        if (order == null)
        {
            return;
        }

        string orderLink = $"{_appUrls.FrontendBaseUrl}/orders/{order.Id}";
        string items = string.Join(", ", order.Items.Select(i => $"{i.Quantity} x {i.ProductName}"));
        string hello = $"Hello {order.CustomerName},";

        string subject;
        string body;

        switch (type)
        {
            case NotificationType.OrderPlaced:
                subject = $"We received your order {order.OrderNumber}";
                body = $"{hello} thank you for your order {order.OrderNumber}. Items: {items}. Total: ₹{order.Total:N2}. " +
                       $"Please complete the payment to confirm it. View your order: {orderLink}";
                break;

            case NotificationType.OrderConfirmed:
                subject = $"Your order {order.OrderNumber} is confirmed";
                body = $"{hello} your order {order.OrderNumber} is confirmed. Total: ₹{order.Total:N2}. " +
                       $"We will tell you when it is shipped. View your order: {orderLink}";
                break;

            case NotificationType.OrderShipped:
                subject = $"Your order {order.OrderNumber} has been shipped";
                body = $"{hello} good news! Your order {order.OrderNumber} is on the way to {order.ShippingAddress}. Track it: {orderLink}";
                break;

            case NotificationType.OrderDelivered:
                subject = $"Your order {order.OrderNumber} was delivered";
                body = $"{hello} your order {order.OrderNumber} was delivered. Thank you for shopping with ShopSphere!";
                break;

            case NotificationType.OrderCancelled:
                subject = $"Your order {order.OrderNumber} was cancelled";
                body = $"{hello} your order {order.OrderNumber} was cancelled. If you paid online, the refund will be processed. Details: {orderLink}";
                break;

            default:
                return; // not an order email
        }

        await QueueEmailAsync(type, order.CustomerEmail, subject, body, order.UserId);
    }

    public async Task QueueLowStockAlertIfNeededAsync(int productId, int quantityRemoved)
    {
        var product = await _dbContext.Products
            .AsNoTracking()
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(p => p.Id == productId);

        if (product == null)
        {
            return;
        }

        // Send the alert only when THIS change crossed the limit
        // (before: above the limit, now: at or below it). So we do not send it on every sale.
        int stockBefore = product.StockQuantity + quantityRemoved;
        bool crossedLimit = stockBefore > product.LowStockThreshold && product.StockQuantity <= product.LowStockThreshold;

        if (!crossedLimit)
        {
            return;
        }

        string subject = product.StockQuantity == 0
            ? $"OUT OF STOCK: {product.Name}"
            : $"Low stock: {product.Name} ({product.StockQuantity} left)";

        string body = $"Product '{product.Name}' (SKU {product.Sku}) has {product.StockQuantity} left. " +
                      $"Low stock limit: {product.LowStockThreshold}. Please restock: {_appUrls.FrontendBaseUrl}/admin/inventory/{product.Id}";

        await QueueEmailAsync(NotificationType.LowStock, _emailSettings.AdminAlertEmail, subject, body, null);
    }

    // =====================================================================
    // ADMIN PAGE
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

        notification.Status = NotificationStatus.Pending;
        await _dbContext.SaveChangesAsync();

        _backgroundJobs.Enqueue<NotificationJob>(job => job.SendAsync(notification.Id));
        return ServiceResult.Success();
    }
}

using ShopSphere.Application.Common;
using ShopSphere.Application.DTOs.Notifications;
using ShopSphere.Domain.Enums;

namespace ShopSphere.Application.Interfaces;

// Puts emails in the queue. It does NOT send them: a background job (Hangfire) does that.
// So the API answers fast and never waits for the email server.
//
// IMPORTANT: call these methods only AFTER your own data is saved/committed,
// because each call saves a Notifications row right away.
public interface INotificationService
{
    // Saves a Notifications row (status Pending) and creates a background job to send it.
    Task QueueEmailAsync(NotificationType type, string toEmail, string subject, string body, int? userId);

    // ----- Ready-made emails -----
    Task QueueOrderEmailAsync(int orderId, NotificationType type);

    // Sends a low stock alert to the admin if this sale pushed the product to (or below) its limit.
    Task QueueLowStockAlertIfNeededAsync(int productId, int quantityRemoved);

    // ----- Admin page -----
    Task<PagedResult<NotificationDto>> GetNotificationsAsync(string? status, int page, int pageSize);

    Task<ServiceResult> ResendAsync(int notificationId);
}

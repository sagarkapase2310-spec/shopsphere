using Hangfire;
using Microsoft.Extensions.Logging;
using ShopSphere.Application.Interfaces;
using ShopSphere.Domain.Enums;
using ShopSphere.Infrastructure.Persistence;

namespace ShopSphere.Infrastructure.BackgroundJobs;

// Hangfire runs this in the background to send ONE email.
public class NotificationJob
{
    private readonly AppDbContext _dbContext;
    private readonly IEmailService _emailService;
    private readonly ILogger<NotificationJob> _logger;

    public NotificationJob(AppDbContext dbContext, IEmailService emailService, ILogger<NotificationJob> logger)
    {
        _dbContext = dbContext;
        _emailService = emailService;
        _logger = logger;
    }

    // Retry policy: if this method throws, Hangfire runs it again
    // 3 more times: after 10 seconds, 30 seconds and 60 seconds.
    // After that, the job stays in the "Failed" list of the Hangfire dashboard.
    [AutomaticRetry(Attempts = 3, DelaysInSeconds = new[] { 10, 30, 60 })]
    public async Task SendAsync(int notificationId)
    {
        var notification = await _dbContext.Notifications.FindAsync(notificationId);
        if (notification == null)
        {
            _logger.LogWarning("Notification {Id} not found. Nothing to send.", notificationId);
            return;
        }

        // Already sent (for example the job ran twice)? Do not send the email again.
        if (notification.Status == NotificationStatus.Sent)
        {
            return;
        }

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
            // Save the error so the admin can see it, then throw again so Hangfire retries.
            notification.Status = NotificationStatus.Failed;
            notification.LastError = ex.Message.Length > 1000 ? ex.Message.Substring(0, 1000) : ex.Message;
            await _dbContext.SaveChangesAsync();

            _logger.LogWarning("Email {Id} to {To} failed (try {Attempt}): {Error}",
                notification.Id, notification.ToEmail, notification.Attempts, ex.Message);
            throw;
        }
    }
}

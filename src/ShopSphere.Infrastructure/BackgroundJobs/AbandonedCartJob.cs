using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ShopSphere.Application.Interfaces;
using ShopSphere.Domain.Enums;
using ShopSphere.Infrastructure.Persistence;
using ShopSphere.Infrastructure.Settings;

namespace ShopSphere.Infrastructure.BackgroundJobs;

// A Hangfire RECURRING job (runs every hour, see Program.cs).
// If a customer left items in the cart for 24 hours, send them a friendly reminder (only once).
public class AbandonedCartJob
{
    private const int HoursBeforeReminder = 24;

    private readonly AppDbContext _dbContext;
    private readonly INotificationService _notificationService;
    private readonly AppUrlSettings _appUrls;
    private readonly ILogger<AbandonedCartJob> _logger;

    public AbandonedCartJob(
        AppDbContext dbContext,
        INotificationService notificationService,
        IOptions<AppUrlSettings> appUrls,
        ILogger<AbandonedCartJob> logger)
    {
        _dbContext = dbContext;
        _notificationService = notificationService;
        _appUrls = appUrls.Value;
        _logger = logger;
    }

    public async Task RunAsync()
    {
        var limit = DateTime.UtcNow.AddHours(-HoursBeforeReminder);

        // Carts that:
        //  - have items,
        //  - were not changed in the last 24 hours,
        //  - did not get a reminder since the last change.
        var carts = await _dbContext.Carts
            .Include(c => c.Items)
                .ThenInclude(i => i.Product)
            .Where(c => c.Items.Any())
            .Where(c => c.Items.Max(i => i.UpdatedAt ?? i.CreatedAt) < limit)
            .Where(c => c.LastReminderSentAt == null || c.LastReminderSentAt < c.Items.Max(i => i.UpdatedAt ?? i.CreatedAt))
            .Take(100)
            .ToListAsync();

        foreach (var cart in carts)
        {
            var user = await _dbContext.Users.FindAsync(cart.UserId);
            if (user == null || string.IsNullOrEmpty(user.Email))
            {
                continue;
            }

            string items = string.Join(", ", cart.Items.Select(i => i.Product.Name));

            await _notificationService.QueueEmailAsync(
                NotificationType.AbandonedCart,
                user.Email,
                "You left something in your cart",
                $"Hello {user.FirstName}, these items are still waiting for you: {items}. " +
                $"Complete your order here: {_appUrls.FrontendBaseUrl}/cart",
                user.Id);

            cart.LastReminderSentAt = DateTime.UtcNow;
            await _dbContext.SaveChangesAsync();
        }

        if (carts.Count > 0)
        {
            _logger.LogInformation("Abandoned cart job: {Count} reminder(s) queued.", carts.Count);
        }
    }
}

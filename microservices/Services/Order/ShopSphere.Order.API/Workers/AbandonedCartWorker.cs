using Microsoft.EntityFrameworkCore;

namespace ShopSphere.Ordering;

// Replaces the Hangfire recurring job "abandoned-cart-reminders" (runs every hour).
// If a customer left items in the cart for 24 hours, publish "order.cart-abandoned" (only once per cart change).
// The Notification service sends the email.
public class AbandonedCartWorker : BackgroundService
{
    private const int HoursBeforeReminder = 24;

    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<AbandonedCartWorker> _logger;

    public AbandonedCartWorker(IServiceProvider serviceProvider, ILogger<AbandonedCartWorker> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunOnceAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Abandoned cart worker failed. Will try again in 1 hour.");
            }

            await Task.Delay(TimeSpan.FromHours(1), stoppingToken);
        }
    }

    private async Task RunOnceAsync()
    {
        using var scope = _serviceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<OrderDbContext>();
        var catalogClient = scope.ServiceProvider.GetRequiredService<CatalogClient>();

        var limit = DateTime.UtcNow.AddHours(-HoursBeforeReminder);

        // Carts that have items, were not changed in the last 24 hours, and did not get a reminder since the last change.
        var carts = await dbContext.Carts
            .Include(c => c.Items)
            .Where(c => c.Items.Any() && c.CustomerEmail != "")
            .Where(c => c.Items.Max(i => i.UpdatedAt ?? i.CreatedAt) < limit)
            .Where(c => c.LastReminderSentAt == null || c.LastReminderSentAt < c.Items.Max(i => i.UpdatedAt ?? i.CreatedAt))
            .Take(100)
            .ToListAsync();

        foreach (var cart in carts)
        {
            // Product names come from the Catalog service.
            var products = await catalogClient.GetProductsAsync(cart.Items.Select(i => i.ProductId).ToList());

            dbContext.OutboxMessages.Add(OutboxMessage.Create(RoutingKeys.CartAbandoned, new CartAbandonedEvent
            {
                UserId = cart.UserId,
                Email = cart.CustomerEmail,
                CustomerName = cart.CustomerName,
                ProductNames = products.Select(p => p.Name).ToList()
            }));

            cart.LastReminderSentAt = DateTime.UtcNow;
            await dbContext.SaveChangesAsync();   // reminder date + event together
        }

        if (carts.Count > 0)
        {
            _logger.LogInformation("Abandoned cart worker: {Count} reminder event(s) published.", carts.Count);
        }
    }
}

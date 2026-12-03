namespace ShopSphere.Ordering;

// Replaces the Hangfire recurring job "cancel-expired-orders".
// A BackgroundService is a simple loop that runs inside the service: work, wait 1 minute, work again...
// Unpaid orders older than 30 minutes are cancelled. The "Cancelled" event makes Catalog give the stock back.
public class ReservationExpiryWorker : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<ReservationExpiryWorker> _logger;

    public ReservationExpiryWorker(IServiceProvider serviceProvider, ILogger<ReservationExpiryWorker> logger)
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
                using var scope = _serviceProvider.CreateScope();
                var orderService = scope.ServiceProvider.GetRequiredService<OrderService>();

                int cancelled = await orderService.CancelExpiredUnpaidOrdersAsync();
                if (cancelled > 0)
                {
                    _logger.LogInformation("Reservation expiry: {Count} unpaid order(s) cancelled.", cancelled);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Reservation expiry worker failed. Will try again in 1 minute.");
            }

            await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
        }
    }
}

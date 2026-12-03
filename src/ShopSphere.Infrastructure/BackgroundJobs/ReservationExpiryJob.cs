using Microsoft.Extensions.Logging;
using ShopSphere.Application.Interfaces;

namespace ShopSphere.Infrastructure.BackgroundJobs;

// A Hangfire RECURRING job (runs every minute, see Program.cs).
// It cancels unpaid orders whose stock reservation time is over, so the stock goes back on sale.
public class ReservationExpiryJob
{
    private readonly IOrderService _orderService;
    private readonly ILogger<ReservationExpiryJob> _logger;

    public ReservationExpiryJob(IOrderService orderService, ILogger<ReservationExpiryJob> logger)
    {
        _orderService = orderService;
        _logger = logger;
    }

    public async Task RunAsync()
    {
        int cancelled = await _orderService.CancelExpiredUnpaidOrdersAsync();

        if (cancelled > 0)
        {
            _logger.LogInformation("Reservation job: {Count} unpaid order(s) cancelled.", cancelled);
        }
    }
}

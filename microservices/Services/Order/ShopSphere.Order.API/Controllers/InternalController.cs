using Microsoft.AspNetCore.Mvc;

namespace ShopSphere.Ordering;

// INTERNAL APIs: only for other services (the gateway does not route /api/internal/...).
[ApiController]
[Route("api/internal")]
public class InternalController : ControllerBase
{
    private readonly OrderService _orderService;

    public InternalController(OrderService orderService)
    {
        _orderService = orderService;
    }

    // GET /api/internal/orders/5     (used by the Payment service: owner, status, total)
    [HttpGet("orders/{id:int}")]
    public async Task<IActionResult> GetOrderSummary(int id)
    {
        var summary = await _orderService.GetSummaryAsync(id);
        if (summary == null)
        {
            return NotFound();
        }

        return Ok(summary);
    }
}

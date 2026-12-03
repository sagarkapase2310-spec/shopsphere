using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ShopSphere.Catalog;

// Admin-only stock management.
[ApiController]
[Route("api/inventory")]
[Authorize(Policy = Policies.AdminOnly)]
public class InventoryController : ControllerBase
{
    private readonly InventoryService _inventoryService;

    public InventoryController(InventoryService inventoryService)
    {
        _inventoryService = inventoryService;
    }

    // GET /api/inventory?search=phone&lowStockOnly=true&page=1
    [HttpGet]
    public async Task<IActionResult> GetInventory(string? search, bool lowStockOnly = false, int page = 1, int pageSize = 20)
    {
        var result = await _inventoryService.GetInventoryAsync(search, lowStockOnly, page, pageSize);
        return Ok(result);
    }

    // GET /api/inventory/report
    [HttpGet("report")]
    public async Task<IActionResult> GetReport()
    {
        var report = await _inventoryService.GetReportAsync();
        return Ok(report);
    }

    // GET /api/inventory/5/history
    [HttpGet("{productId:int}/history")]
    public async Task<IActionResult> GetHistory(int productId)
    {
        var history = await _inventoryService.GetHistoryAsync(productId);
        return Ok(history);
    }

    // POST /api/inventory/5/adjust     body: { "quantityChange": 20, "reason": "New delivery" }
    [HttpPost("{productId:int}/adjust")]
    public async Task<IActionResult> AdjustStock(int productId, AdjustStockRequest request)
    {
        var result = await _inventoryService.AdjustStockAsync(productId, request, User.GetUserId());
        if (!result.Succeeded)
        {
            return BadRequest(new { message = result.Errors[0] });
        }

        return Ok(result.Data);
    }

    // PUT /api/inventory/5/threshold   body: { "lowStockThreshold": 10 }
    [HttpPut("{productId:int}/threshold")]
    public async Task<IActionResult> SetThreshold(int productId, SetThresholdRequest request)
    {
        var result = await _inventoryService.SetThresholdAsync(productId, request.LowStockThreshold);
        if (!result.Succeeded)
        {
            return NotFound(new { message = result.Errors[0] });
        }

        return Ok(result.Data);
    }
}

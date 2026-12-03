using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopSphere.API.Authorization;
using ShopSphere.Application.DTOs.Reports;
using ShopSphere.Application.Interfaces;

namespace ShopSphere.API.Controllers;

// Dashboard and reports. Admins only.
[ApiController]
[Route("api/admin")]
[Authorize(Policy = Policies.AdminOnly)]
public class ReportsController : ControllerBase
{
    private readonly IReportService _reportService;

    public ReportsController(IReportService reportService)
    {
        _reportService = reportService;
    }

    // GET /api/admin/dashboard
    [HttpGet("dashboard")]
    public async Task<IActionResult> GetDashboard()
    {
        var dashboard = await _reportService.GetDashboardAsync();
        return Ok(dashboard);
    }

    // GET /api/admin/reports/sales?from=2026-11-01&to=2026-11-30&groupBy=day
    [HttpGet("reports/{reportType}")]
    public async Task<IActionResult> GetReport(string reportType, [FromQuery] ReportFilter filter)
    {
        var result = await _reportService.GetReportAsync(reportType, filter);
        if (!result.Succeeded)
        {
            return BadRequest(new { message = result.Errors[0] });
        }

        return Ok(result.Data);
    }

    // GET /api/admin/reports/sales/export?from=...&to=...   -> downloads a .csv file
    [HttpGet("reports/{reportType}/export")]
    public async Task<IActionResult> ExportReport(string reportType, [FromQuery] ReportFilter filter)
    {
        var result = await _reportService.GetReportAsync(reportType, filter);
        if (!result.Succeeded)
        {
            return BadRequest(new { message = result.Errors[0] });
        }

        string csv = _reportService.ToCsv(result.Data!);

        // The UTF-8 "BOM" at the start helps Excel show ₹ and other special letters correctly.
        byte[] bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv)).ToArray();

        string fileName = $"{reportType}-report-{DateTime.UtcNow:yyyyMMdd-HHmm}.csv";
        return File(bytes, "text/csv", fileName);
    }
}

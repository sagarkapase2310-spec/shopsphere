using ShopSphere.Application.Common;
using ShopSphere.Application.DTOs.Reports;

namespace ShopSphere.Application.Interfaces;

public interface IReportService
{
    Task<DashboardDto> GetDashboardAsync();

    // reportType: "sales", "products", "customers", "inventory", "order-status"
    Task<ServiceResult<ReportResult>> GetReportAsync(string reportType, ReportFilter filter);

    // The same report as CSV text (opens in Excel).
    string ToCsv(ReportResult report);
}

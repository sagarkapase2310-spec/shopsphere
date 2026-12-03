namespace ShopSphere.Application.DTOs.Reports;

// ---------- Dashboard ----------

public class DashboardDto
{
    public decimal TotalRevenue { get; set; }
    public int TotalOrders { get; set; }
    public int PendingOrders { get; set; }
    public int DeliveredOrders { get; set; }
    public int CancelledOrders { get; set; }
    public int TotalCustomers { get; set; }

    public List<BestSellerDto> BestSellers { get; set; } = new();
    public List<LowStockProductDto> LowStockProducts { get; set; } = new();
    public List<MonthlySalesDto> MonthlySales { get; set; } = new();
}

public class BestSellerDto
{
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public int QuantitySold { get; set; }
    public decimal Revenue { get; set; }
}

public class LowStockProductDto
{
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public int StockQuantity { get; set; }
    public int LowStockThreshold { get; set; }
}

public class MonthlySalesDto
{
    public int Year { get; set; }
    public int Month { get; set; }
    public int Orders { get; set; }
    public decimal Revenue { get; set; }
}

// ---------- Reports ----------
// Every report uses the SAME simple shape: a title, columns and rows.
// So the React app needs only ONE table to show any report, and the CSV export uses the same data.

public class ReportColumn
{
    public string Name { get; set; } = string.Empty;

    // "text", "number", "money" or "date" -> tells the UI how to format the value.
    public string Type { get; set; } = "text";
}

public class ReportResult
{
    public string Title { get; set; } = string.Empty;
    public List<ReportColumn> Columns { get; set; } = new();

    // Each row has one value per column (same order as Columns).
    public List<object?[]> Rows { get; set; } = new();
}

// Filters from the URL: /api/admin/reports/sales?from=2026-11-01&to=2026-11-30&groupBy=day
public class ReportFilter
{
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }

    // Only for the sales report: "day" or "month"
    public string? GroupBy { get; set; }
}

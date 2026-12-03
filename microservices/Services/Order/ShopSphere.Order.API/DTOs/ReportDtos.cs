namespace ShopSphere.Ordering;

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

public class MonthlySalesDto
{
    public int Year { get; set; }
    public int Month { get; set; }
    public int Orders { get; set; }
    public decimal Revenue { get; set; }
}

// ---------- Reports ----------
// ReportColumn and ReportResult are in ShopSphere.Contracts (the Catalog service also makes a report).

// Filters from the URL: /api/admin/reports/sales?from=2026-11-01&to=2026-11-30&groupBy=day
public class ReportFilter
{
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }

    // Only for the sales report: "day" or "month"
    public string? GroupBy { get; set; }
}

using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using ShopSphere.Application.Common;
using ShopSphere.Application.DTOs.Reports;
using ShopSphere.Application.Interfaces;
using ShopSphere.Domain.Common;
using ShopSphere.Domain.Entities;
using ShopSphere.Domain.Enums;
using ShopSphere.Infrastructure.Persistence;

namespace ShopSphere.Infrastructure.Services;

// All numbers are calculated by SQL Server (GROUP BY, SUM, COUNT), not in C# loops.
// Dates are in UTC (the same as in the database).
public class ReportService : IReportService
{
    // Orders that count as a SALE (money we keep).
    // Not counted: Pending (not paid yet), Cancelled, PaymentFailed, ReturnRequested, Returned, Refunded.
    private static readonly OrderStatus[] SoldStatuses =
    {
        OrderStatus.Confirmed,
        OrderStatus.Processing,
        OrderStatus.Shipped,
        OrderStatus.Delivered
    };

    private readonly AppDbContext _dbContext;

    public ReportService(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    // =====================================================================
    // DASHBOARD
    // =====================================================================
    public async Task<DashboardDto> GetDashboardAsync()
    {
        var orders = _dbContext.Orders.AsNoTracking();
        var soldOrders = orders.Where(o => SoldStatuses.Contains(o.Status));

        // Phase 9: ONE query for all order numbers (before: 5 queries, each reading all orders).
        //   SELECT Status, COUNT(*), SUM(Total) FROM Orders GROUP BY Status
        // It returns only ~10 rows (one per status). Then we add them up in C#.
        var byStatus = await orders
            .GroupBy(o => o.Status)
            .Select(g => new { Status = g.Key, Count = g.Count(), Total = g.Sum(o => o.Total) })
            .ToListAsync();

        var dashboard = new DashboardDto
        {
            TotalRevenue = byStatus.Where(x => SoldStatuses.Contains(x.Status)).Sum(x => x.Total),
            TotalOrders = byStatus.Sum(x => x.Count),
            PendingOrders = byStatus.Where(x => x.Status == OrderStatus.Pending).Sum(x => x.Count),
            DeliveredOrders = byStatus.Where(x => x.Status == OrderStatus.Delivered).Sum(x => x.Count),
            CancelledOrders = byStatus.Where(x => x.Status == OrderStatus.Cancelled).Sum(x => x.Count),

            // Users who have the "Customer" role (join UserRoles + Roles).
            TotalCustomers = await (
                from userRole in _dbContext.UserRoles
                join role in _dbContext.Roles on userRole.RoleId equals role.Id
                where role.Name == Roles.Customer
                select userRole.UserId).CountAsync()
        };

        // Top 5 best sellers: GROUP BY product, SUM quantity.
        dashboard.BestSellers = await _dbContext.OrderItems
            .AsNoTracking()
            .Where(i => SoldStatuses.Contains(i.Order.Status))
            .GroupBy(i => new { i.ProductId, i.ProductName })
            .Select(g => new BestSellerDto
            {
                ProductId = g.Key.ProductId,
                ProductName = g.Key.ProductName,
                QuantitySold = g.Sum(i => i.Quantity),
                Revenue = g.Sum(i => i.LineTotal)
            })
            .OrderByDescending(x => x.QuantitySold)
            .Take(5)
            .ToListAsync();

        // Products at or below their low stock limit.
        dashboard.LowStockProducts = await _dbContext.Products
            .AsNoTracking()
            .Where(p => p.StockQuantity <= p.LowStockThreshold)
            .OrderBy(p => p.StockQuantity)
            .Take(10)
            .Select(p => new LowStockProductDto
            {
                ProductId = p.Id,
                ProductName = p.Name,
                Sku = p.Sku,
                StockQuantity = p.StockQuantity,
                LowStockThreshold = p.LowStockThreshold
            })
            .ToListAsync();

        // Monthly sales for the last 12 months: GROUP BY year, month.
        var firstMonth = new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1).AddMonths(-11);

        var monthsWithSales = await soldOrders
            .Where(o => o.CreatedAt >= firstMonth)
            .GroupBy(o => new { o.CreatedAt.Year, o.CreatedAt.Month })
            .Select(g => new MonthlySalesDto
            {
                Year = g.Key.Year,
                Month = g.Key.Month,
                Orders = g.Count(),
                Revenue = g.Sum(o => o.Total)
            })
            .ToListAsync();

        // Fill all 12 months, so months with no sales show as 0 (a chart needs every month).
        for (int i = 0; i < 12; i++)
        {
            var month = firstMonth.AddMonths(i);
            var found = monthsWithSales.FirstOrDefault(m => m.Year == month.Year && m.Month == month.Month);

            dashboard.MonthlySales.Add(found ?? new MonthlySalesDto { Year = month.Year, Month = month.Month });
        }

        return dashboard;
    }

    // =====================================================================
    // REPORTS
    // =====================================================================
    public async Task<ServiceResult<ReportResult>> GetReportAsync(string reportType, ReportFilter filter)
    {
        // Default date range: the last 30 days.
        DateTime from = (filter.From ?? DateTime.UtcNow.AddDays(-29)).Date;
        DateTime to = (filter.To ?? DateTime.UtcNow).Date;

        if (from > to)
        {
            return ServiceResult<ReportResult>.Failure("'From' date must be before 'To' date.");
        }

        // "to" is a whole day, so we take everything before the NEXT day.
        DateTime toExclusive = to.AddDays(1);

        switch (reportType)
        {
            case "sales":
                return ServiceResult<ReportResult>.Success(await SalesReportAsync(from, toExclusive, filter.GroupBy));
            case "products":
                return ServiceResult<ReportResult>.Success(await ProductReportAsync(from, toExclusive));
            case "customers":
                return ServiceResult<ReportResult>.Success(await CustomerReportAsync(from, toExclusive));
            case "inventory":
                return ServiceResult<ReportResult>.Success(await InventoryReportAsync());
            case "order-status":
                return ServiceResult<ReportResult>.Success(await OrderStatusReportAsync(from, toExclusive));
            default:
                return ServiceResult<ReportResult>.Failure($"Unknown report '{reportType}'. Use: sales, products, customers, inventory, order-status.");
        }
    }

    // ----- 1. Sales report (by day or by month) -----
    private async Task<ReportResult> SalesReportAsync(DateTime from, DateTime toExclusive, string? groupBy)
    {
        var soldOrders = _dbContext.Orders
            .AsNoTracking()
            .Where(o => SoldStatuses.Contains(o.Status) && o.CreatedAt >= from && o.CreatedAt < toExclusive);

        var soldItems = _dbContext.OrderItems
            .AsNoTracking()
            .Where(i => SoldStatuses.Contains(i.Order.Status) && i.Order.CreatedAt >= from && i.Order.CreatedAt < toExclusive);

        var report = new ReportResult
        {
            Columns =
            {
                new ReportColumn { Name = groupBy == "month" ? "Month" : "Date", Type = "text" },
                new ReportColumn { Name = "Orders", Type = "number" },
                new ReportColumn { Name = "Items sold", Type = "number" },
                new ReportColumn { Name = "Discount", Type = "money" },
                new ReportColumn { Name = "Revenue", Type = "money" },
                new ReportColumn { Name = "Average order", Type = "money" }
            }
        };

        if (groupBy == "month")
        {
            report.Title = "Monthly sales";

            // Phase 9: two simple GROUP BY queries instead of one query with a sub-query for EVERY order.
            var rows = await soldOrders
                .GroupBy(o => new { o.CreatedAt.Year, o.CreatedAt.Month })
                .Select(g => new
                {
                    g.Key.Year,
                    g.Key.Month,
                    Orders = g.Count(),
                    Discount = g.Sum(o => o.Discount),
                    Revenue = g.Sum(o => o.Total)
                })
                .OrderBy(x => x.Year).ThenBy(x => x.Month)
                .ToListAsync();

            var itemsPerMonth = await soldItems
                .GroupBy(i => new { i.Order.CreatedAt.Year, i.Order.CreatedAt.Month })
                .Select(g => new { g.Key.Year, g.Key.Month, Items = g.Sum(i => i.Quantity) })
                .ToListAsync();

            foreach (var r in rows)
            {
                int items = itemsPerMonth.Where(x => x.Year == r.Year && x.Month == r.Month).Sum(x => x.Items);
                string monthName = new DateTime(r.Year, r.Month, 1).ToString("MMM yyyy", CultureInfo.InvariantCulture);
                report.Rows.Add(new object?[] { monthName, r.Orders, items, r.Discount, r.Revenue, Math.Round(r.Revenue / r.Orders, 2) });
            }
        }
        else
        {
            report.Title = "Daily sales";

            var rows = await soldOrders
                .GroupBy(o => o.CreatedAt.Date)
                .Select(g => new
                {
                    Day = g.Key,
                    Orders = g.Count(),
                    Discount = g.Sum(o => o.Discount),
                    Revenue = g.Sum(o => o.Total)
                })
                .OrderBy(x => x.Day)
                .ToListAsync();

            var itemsPerDay = await soldItems
                .GroupBy(i => i.Order.CreatedAt.Date)
                .Select(g => new { Day = g.Key, Items = g.Sum(i => i.Quantity) })
                .ToListAsync();

            foreach (var r in rows)
            {
                int items = itemsPerDay.Where(x => x.Day == r.Day).Sum(x => x.Items);
                report.Rows.Add(new object?[] { r.Day.ToString("yyyy-MM-dd"), r.Orders, items, r.Discount, r.Revenue, Math.Round(r.Revenue / r.Orders, 2) });
            }
        }

        return report;
    }

    // ----- 2. Product performance -----
    private async Task<ReportResult> ProductReportAsync(DateTime from, DateTime toExclusive)
    {
        var rows = await _dbContext.OrderItems
            .AsNoTracking()
            .Where(i => SoldStatuses.Contains(i.Order.Status) && i.Order.CreatedAt >= from && i.Order.CreatedAt < toExclusive)
            .GroupBy(i => new { i.ProductId, i.ProductName, i.Sku })
            .Select(g => new
            {
                g.Key.ProductName,
                g.Key.Sku,
                Orders = g.Select(i => i.OrderId).Distinct().Count(),
                Quantity = g.Sum(i => i.Quantity),
                Revenue = g.Sum(i => i.LineTotal)
            })
            .OrderByDescending(x => x.Revenue)
            .ToListAsync();

        var report = new ReportResult
        {
            Title = "Product performance",
            Columns =
            {
                new ReportColumn { Name = "Product", Type = "text" },
                new ReportColumn { Name = "SKU", Type = "text" },
                new ReportColumn { Name = "Orders", Type = "number" },
                new ReportColumn { Name = "Quantity sold", Type = "number" },
                new ReportColumn { Name = "Revenue", Type = "money" }
            }
        };

        foreach (var r in rows)
        {
            report.Rows.Add(new object?[] { r.ProductName, r.Sku, r.Orders, r.Quantity, r.Revenue });
        }

        return report;
    }

    // ----- 3. Customer purchase history -----
    private async Task<ReportResult> CustomerReportAsync(DateTime from, DateTime toExclusive)
    {
        var rows = await _dbContext.Orders
            .AsNoTracking()
            .Where(o => SoldStatuses.Contains(o.Status) && o.CreatedAt >= from && o.CreatedAt < toExclusive)
            .GroupBy(o => new { o.UserId, o.CustomerName, o.CustomerEmail })
            .Select(g => new
            {
                g.Key.CustomerName,
                g.Key.CustomerEmail,
                Orders = g.Count(),
                TotalSpent = g.Sum(o => o.Total),
                FirstOrder = g.Min(o => o.CreatedAt),
                LastOrder = g.Max(o => o.CreatedAt)
            })
            .OrderByDescending(x => x.TotalSpent)
            .ToListAsync();

        var report = new ReportResult
        {
            Title = "Customer purchases",
            Columns =
            {
                new ReportColumn { Name = "Customer", Type = "text" },
                new ReportColumn { Name = "Email", Type = "text" },
                new ReportColumn { Name = "Orders", Type = "number" },
                new ReportColumn { Name = "Total spent", Type = "money" },
                new ReportColumn { Name = "First order", Type = "date" },
                new ReportColumn { Name = "Last order", Type = "date" }
            }
        };

        foreach (var r in rows)
        {
            report.Rows.Add(new object?[] { r.CustomerName, r.CustomerEmail, r.Orders, r.TotalSpent, r.FirstOrder, r.LastOrder });
        }

        return report;
    }

    // ----- 4. Inventory (today's stock, no date filter) -----
    private async Task<ReportResult> InventoryReportAsync()
    {
        var products = await _dbContext.Products
            .AsNoTracking()
            .OrderBy(p => p.Name)
            .Select(p => new
            {
                p.Name,
                p.Sku,
                p.IsActive,
                p.StockQuantity,
                p.LowStockThreshold,
                p.Price,
                StockValue = p.Price * p.StockQuantity
            })
            .ToListAsync();

        var report = new ReportResult
        {
            Title = "Inventory (today)",
            Columns =
            {
                new ReportColumn { Name = "Product", Type = "text" },
                new ReportColumn { Name = "SKU", Type = "text" },
                new ReportColumn { Name = "Active", Type = "text" },
                new ReportColumn { Name = "Stock", Type = "number" },
                new ReportColumn { Name = "Low stock limit", Type = "number" },
                new ReportColumn { Name = "Status", Type = "text" },
                new ReportColumn { Name = "Price", Type = "money" },
                new ReportColumn { Name = "Stock value", Type = "money" }
            }
        };

        foreach (var p in products)
        {
            string status = p.StockQuantity == 0 ? "Out of stock" : (p.StockQuantity <= p.LowStockThreshold ? "Low" : "OK");
            report.Rows.Add(new object?[] { p.Name, p.Sku, p.IsActive ? "Yes" : "No", p.StockQuantity, p.LowStockThreshold, status, p.Price, p.StockValue });
        }

        return report;
    }

    // ----- 5. Order status (ALL statuses, not only sold) -----
    private async Task<ReportResult> OrderStatusReportAsync(DateTime from, DateTime toExclusive)
    {
        var rows = await _dbContext.Orders
            .AsNoTracking()
            .Where(o => o.CreatedAt >= from && o.CreatedAt < toExclusive)
            .GroupBy(o => o.Status)
            .Select(g => new
            {
                Status = g.Key,
                Orders = g.Count(),
                Amount = g.Sum(o => o.Total)
            })
            .ToListAsync();

        int totalOrders = rows.Sum(r => r.Orders);

        var report = new ReportResult
        {
            Title = "Orders by status",
            Columns =
            {
                new ReportColumn { Name = "Status", Type = "text" },
                new ReportColumn { Name = "Orders", Type = "number" },
                new ReportColumn { Name = "Share %", Type = "number" },
                new ReportColumn { Name = "Order value", Type = "money" }
            }
        };

        foreach (var r in rows.OrderByDescending(r => r.Orders))
        {
            decimal share = totalOrders == 0 ? 0 : Math.Round(r.Orders * 100m / totalOrders, 1);
            report.Rows.Add(new object?[] { r.Status.ToString(), r.Orders, share, r.Amount });
        }

        return report;
    }

    // =====================================================================
    // CSV EXPORT
    // =====================================================================
    public string ToCsv(ReportResult report)
    {
        var csv = new StringBuilder();

        // Header line
        csv.AppendLine(string.Join(",", report.Columns.Select(c => CsvValue(c.Name))));

        // One line per row
        foreach (var row in report.Rows)
        {
            var values = new List<string>();
            foreach (var value in row)
            {
                values.Add(CsvValue(FormatForCsv(value)));
            }
            csv.AppendLine(string.Join(",", values));
        }

        return csv.ToString();
    }

    private static string FormatForCsv(object? value)
    {
        if (value == null) return "";
        if (value is DateTime date) return date.ToString("yyyy-MM-dd HH:mm");
        if (value is decimal number) return number.ToString("0.00", CultureInfo.InvariantCulture);
        return Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
    }

    // CSV rule: if a value has a comma, quote or new line, put it in "quotes" and double the inner quotes.
    private static string CsvValue(string text)
    {
        // Safety: a value starting with = + - @ can run as a formula in Excel. Add ' in front.
        if (text.Length > 0 && "=+-@".Contains(text[0]) && !decimal.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out _))
        {
            text = "'" + text;
        }

        if (text.Contains(',') || text.Contains('"') || text.Contains('\n'))
        {
            return "\"" + text.Replace("\"", "\"\"") + "\"";
        }

        return text;
    }
}

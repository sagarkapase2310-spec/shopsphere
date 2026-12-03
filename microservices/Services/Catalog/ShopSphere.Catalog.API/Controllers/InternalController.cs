using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ShopSphere.Catalog;

// INTERNAL APIs: only for other services (the gateway does not route /api/internal/...).
[ApiController]
[Route("api/internal")]
public class InternalController : ControllerBase
{
    private readonly CatalogDbContext _dbContext;

    public InternalController(CatalogDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    // POST /api/internal/products/lookup     body: { "productIds": [1, 2, 3] }
    // Used by the Order service: cart prices and the order snapshot (name, SKU, price).
    [HttpPost("products/lookup")]
    public async Task<IActionResult> LookupProducts(ProductLookupRequest request)
    {
        var products = await _dbContext.Products
            .AsNoTracking()
            .IgnoreQueryFilters()   // also deleted products, so the cart can say "not available any more"
            .Where(p => request.ProductIds.Contains(p.Id))
            .Select(p => new ProductInfo
            {
                Id = p.Id,
                Name = p.Name,
                Sku = p.Sku,
                Price = p.Price,
                StockQuantity = p.StockQuantity,
                IsActive = p.IsActive,
                IsDeleted = p.IsDeleted,
                MainImageUrl = p.Images.Where(i => i.IsMain).Select(i => i.ImageUrl).FirstOrDefault()
            })
            .ToListAsync();

        return Ok(products);
    }

    // GET /api/internal/low-stock     (admin dashboard in the Order service)
    [HttpGet("low-stock")]
    public async Task<IActionResult> GetLowStock()
    {
        var products = await _dbContext.Products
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

        return Ok(products);
    }

    // GET /api/internal/reports/inventory     (reports page in the Order service)
    [HttpGet("reports/inventory")]
    public async Task<IActionResult> GetInventoryReport()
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

        return Ok(report);
    }
}

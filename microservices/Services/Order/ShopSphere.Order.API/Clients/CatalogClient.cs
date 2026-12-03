using System.Net.Http.Json;

namespace ShopSphere.Ordering;

// Calls the Catalog service over HTTP (synchronous, "I need the answer now").
// The base address (http://localhost:5102) comes from appsettings: ServiceUrls:Catalog
public class CatalogClient
{
    private readonly HttpClient _httpClient;

    public CatalogClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    // Today's name, price and stock of some products.
    public async Task<List<ProductInfo>> GetProductsAsync(List<int> productIds)
    {
        if (productIds.Count == 0)
        {
            return new List<ProductInfo>();
        }

        var response = await _httpClient.PostAsJsonAsync("/api/internal/products/lookup",
            new ProductLookupRequest { ProductIds = productIds });

        // Throws an error if Catalog answered 4xx / 5xx.
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<List<ProductInfo>>() ?? new List<ProductInfo>();
    }

    public async Task<ProductInfo?> GetProductAsync(int productId)
    {
        var products = await GetProductsAsync(new List<int> { productId });
        return products.FirstOrDefault();
    }

    public async Task<List<LowStockProductDto>> GetLowStockProductsAsync()
    {
        return await _httpClient.GetFromJsonAsync<List<LowStockProductDto>>("/api/internal/low-stock")
            ?? new List<LowStockProductDto>();
    }

    public async Task<ReportResult> GetInventoryReportAsync()
    {
        return await _httpClient.GetFromJsonAsync<ReportResult>("/api/internal/reports/inventory")
            ?? new ReportResult();
    }
}

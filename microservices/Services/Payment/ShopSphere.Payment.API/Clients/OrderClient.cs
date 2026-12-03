using System.Net;
using System.Net.Http.Json;

namespace ShopSphere.Payments;

// Calls the Order service over HTTP. Base address from appsettings: ServiceUrls:Order
public class OrderClient
{
    private readonly HttpClient _httpClient;

    public OrderClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    // Owner, status, stock status and total of one order. null = order does not exist.
    public async Task<OrderSummary?> GetOrderAsync(int orderId)
    {
        var response = await _httpClient.GetAsync($"/api/internal/orders/{orderId}");

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<OrderSummary>();
    }
}

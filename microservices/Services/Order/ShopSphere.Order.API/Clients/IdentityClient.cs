using System.Net.Http.Json;

namespace ShopSphere.Ordering;

// Calls the Identity service over HTTP. Base address from appsettings: ServiceUrls:Identity
public class IdentityClient
{
    private readonly HttpClient _httpClient;

    public IdentityClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    // Number of users with the Customer role (for the admin dashboard).
    public async Task<int> GetCustomerCountAsync()
    {
        var answer = await _httpClient.GetFromJsonAsync<CustomerCountAnswer>("/api/internal/customer-count");
        return answer?.Count ?? 0;
    }

    private class CustomerCountAnswer
    {
        public int Count { get; set; }
    }
}

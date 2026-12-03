using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace ShopSphere.IntegrationTests.Api;

// Scenario 3: product creation (through the real API).
[Collection("Api")]
public class ProductApiTests
{
    private const string SkipMessage = "No SQL Server connection (see TestDatabase).";
    private readonly ApiFixture _api;

    public ProductApiTests(ApiFixture api)
    {
        _api = api;
    }

    private static async Task<int> GetAnyCategoryIdAsync(HttpClient client)
    {
        var categories = await client.GetFromJsonAsync<JsonElement>("/api/categories");
        return categories[0].GetProperty("id").GetInt32();
    }

    [SkippableFact]
    public async Task Admin_creates_a_product_and_customers_can_see_it()
    {
        Skip.IfNot(_api.IsReady, SkipMessage);
        var admin = await _api.CreateLoggedInClientAsync(ApiFixture.AdminEmail, ApiFixture.AdminPassword);
        int categoryId = await GetAnyCategoryIdAsync(admin);
        string sku = "API-" + Guid.NewGuid().ToString("N").Substring(0, 8).ToUpper();

        var response = await admin.PostAsJsonAsync("/api/products",
            new { name = "Test Watch", sku, price = 1999, stockQuantity = 7, categoryId, isActive = true });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<JsonElement>();
        int id = created.GetProperty("id").GetInt32();

        // A customer (no login) can open it.
        var publicProduct = await _api.CreateClient().GetFromJsonAsync<JsonElement>($"/api/products/{id}");
        Assert.Equal("Test Watch", publicProduct.GetProperty("name").GetString());
        Assert.Equal(7, publicProduct.GetProperty("stockQuantity").GetInt32());
    }

    [SkippableFact]
    public async Task Invalid_product_returns_400_with_clear_messages()
    {
        Skip.IfNot(_api.IsReady, SkipMessage);
        var admin = await _api.CreateLoggedInClientAsync(ApiFixture.AdminEmail, ApiFixture.AdminPassword);

        var response = await admin.PostAsJsonAsync("/api/products",
            new { name = "", sku = "bad sku", price = 0, categoryId = 0 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        string text = await response.Content.ReadAsStringAsync();
        Assert.Contains("Product name is required.", text);
        Assert.Contains("Price must be more than 0.", text);
    }

    [SkippableFact]
    public async Task Duplicate_sku_returns_400()
    {
        Skip.IfNot(_api.IsReady, SkipMessage);
        var admin = await _api.CreateLoggedInClientAsync(ApiFixture.AdminEmail, ApiFixture.AdminPassword);
        int categoryId = await GetAnyCategoryIdAsync(admin);

        // "MOB-APL-16" is one of the sample products.
        var response = await admin.PostAsJsonAsync("/api/products",
            new { name = "Copy", sku = "MOB-APL-16", price = 10, categoryId });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("already used", await response.Content.ReadAsStringAsync());
    }
}

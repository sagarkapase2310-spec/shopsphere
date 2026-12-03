using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ShopSphere.IntegrationTests.Api;

// Starts the REAL ShopSphere API once (in memory, no real network port) for all API tests.
// It uses its own database "ShopSphereDb_ApiTests", which is deleted and created again on every test run.
//
// WebApplicationFactory<Program> = runs Program.cs exactly like "dotnet run",
// and gives us an HttpClient that talks to it.
public class ApiFixture : IAsyncLifetime
{
    public const string WebhookSecret = "api-test-webhook-secret";
    public const string AdminEmail = "admin@shopsphere.com";
    public const string AdminPassword = "Admin@123";

    private WebApplicationFactory<Program>? _factory;

    // null = no SQL Server found -> the tests are skipped.
    public bool IsReady => _factory != null;

    public async Task InitializeAsync()
    {
        string? connectionString = TestDatabase.GetConnectionString("ShopSphereDb_ApiTests");
        if (connectionString == null)
        {
            return;
        }

        // 1. Fresh database from our migrations.
        await TestDatabase.ResetAsync(connectionString);

        // 2. Settings for the test API. Environment variables win over appsettings and user-secrets.
        //    (Two underscores "__" = ":" in a setting name.)
        Environment.SetEnvironmentVariable("ConnectionStrings__SQLServerConn", connectionString);
        Environment.SetEnvironmentVariable("JwtSettings__SecretKey", "api-test-jwt-secret-key-at-least-32-characters-long");
        Environment.SetEnvironmentVariable("PaymentSettings__WebhookSecret", WebhookSecret);
        Environment.SetEnvironmentVariable("SeedSettings__SuperAdminPassword", "SuperAdmin@123");
        Environment.SetEnvironmentVariable("SeedSettings__AdminPassword", AdminPassword);
        Environment.SetEnvironmentVariable("RateLimitSettings__AuthPermitPerMinute", "100000");   // tests log in a lot
        Environment.SetEnvironmentVariable("RateLimitSettings__GeneralPermitPerMinute", "100000");

        // 3. Start the API. "Development" = sample products are created, and the test payment gateway is on.
        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder => builder.UseEnvironment("Development"));

        // The first client starts the app (runs the seeder).
        _factory.CreateClient();
    }

    public async Task DisposeAsync()
    {
        if (_factory != null)
        {
            await _factory.DisposeAsync();
        }
    }

    // A client with no login.
    public HttpClient CreateClient()
    {
        return _factory!.CreateClient();
    }

    // A client that is logged in (has "Authorization: Bearer <token>").
    public async Task<HttpClient> CreateLoggedInClientAsync(string email, string password)
    {
        var client = _factory!.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
        response.EnsureSuccessStatusCode();

        var body = await response.Content.ReadFromJsonAsync<LoginResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body!.AccessToken);
        return client;
    }

    // Registers a NEW customer (unique email) and returns a logged-in client.
    public async Task<HttpClient> CreateNewCustomerAsync()
    {
        string email = $"customer-{Guid.NewGuid():N}@test.com";
        const string password = "Customer@123";

        var client = _factory!.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/register",
            new { firstName = "Test", lastName = "Customer", email, password });
        response.EnsureSuccessStatusCode();

        var body = await response.Content.ReadFromJsonAsync<LoginResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body!.AccessToken);
        return client;
    }

    private class LoginResponse
    {
        public string AccessToken { get; set; } = string.Empty;
    }
}

// All API test classes share ONE running API (starting it is slow, and Serilog can be set up only once per process).
[CollectionDefinition("Api")]
public class ApiCollection : ICollectionFixture<ApiFixture>
{
}

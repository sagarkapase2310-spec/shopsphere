using System.Net;
using System.Net.Http.Json;

namespace ShopSphere.IntegrationTests.Api;

// Scenario 1: valid and invalid login.  Scenario 2: unauthorized API access.
[Collection("Api")]
public class AuthApiTests
{
    private const string SkipMessage = "No SQL Server connection (see TestDatabase).";
    private readonly ApiFixture _api;

    public AuthApiTests(ApiFixture api)
    {
        _api = api;
    }

    [SkippableFact]
    public async Task Login_with_the_right_password_returns_a_token_and_a_refresh_cookie()
    {
        Skip.IfNot(_api.IsReady, SkipMessage);
        var client = _api.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/login",
            new { email = ApiFixture.AdminEmail, password = ApiFixture.AdminPassword });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        Assert.False(string.IsNullOrEmpty(body!["accessToken"].ToString()));

        // The refresh token is in an HttpOnly cookie, NOT in the JSON body.
        Assert.False(body.ContainsKey("refreshToken"));
        string cookie = string.Join(";", response.Headers.GetValues("Set-Cookie"));
        Assert.Contains("refreshToken=", cookie);
        Assert.Contains("httponly", cookie.ToLower());
    }

    [SkippableFact]
    public async Task Login_with_a_wrong_password_returns_401()
    {
        Skip.IfNot(_api.IsReady, SkipMessage);
        var client = _api.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/login",
            new { email = ApiFixture.AdminEmail, password = "Wrong@123" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [SkippableFact]
    public async Task Calling_a_protected_api_without_a_token_returns_401()
    {
        Skip.IfNot(_api.IsReady, SkipMessage);
        var client = _api.CreateClient();

        var response = await client.GetAsync("/api/users/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [SkippableFact]
    public async Task A_customer_calling_an_admin_api_gets_403()
    {
        Skip.IfNot(_api.IsReady, SkipMessage);
        var customer = await _api.CreateNewCustomerAsync();

        var dashboard = await customer.GetAsync("/api/admin/dashboard");
        var createProduct = await customer.PostAsJsonAsync("/api/products", new { name = "x" });

        Assert.Equal(HttpStatusCode.Forbidden, dashboard.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, createProduct.StatusCode);
    }

    [SkippableFact]
    public async Task An_admin_can_call_an_admin_api()
    {
        Skip.IfNot(_api.IsReady, SkipMessage);
        var admin = await _api.CreateLoggedInClientAsync(ApiFixture.AdminEmail, ApiFixture.AdminPassword);

        var response = await admin.GetAsync("/api/admin/dashboard");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}

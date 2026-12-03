using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ShopSphere.IntegrationTests.Api;

// Scenario 7: duplicate order requests.  Scenario 9: duplicate payment webhook.  Scenario 10: order cancellation.
[Collection("Api")]
public class OrderAndPaymentApiTests
{
    private const string SkipMessage = "No SQL Server connection (see TestDatabase).";
    private const string TShirtSku = "FAS-TSH-001"; // sample product with stock 100

    private readonly ApiFixture _api;

    public OrderAndPaymentApiTests(ApiFixture api)
    {
        _api = api;
    }

    // ---------------- helpers ----------------

    private async Task<int> GetProductIdAsync(string sku)
    {
        var admin = await _api.CreateLoggedInClientAsync(ApiFixture.AdminEmail, ApiFixture.AdminPassword);
        var list = await admin.GetFromJsonAsync<JsonElement>($"/api/products/manage?search={sku}");
        return list.GetProperty("items")[0].GetProperty("id").GetInt32();
    }

    private async Task<int> GetStockAsync(int productId)
    {
        var admin = await _api.CreateLoggedInClientAsync(ApiFixture.AdminEmail, ApiFixture.AdminPassword);
        var product = await admin.GetFromJsonAsync<JsonElement>($"/api/products/manage/{productId}");
        return product.GetProperty("stockQuantity").GetInt32();
    }

    // New customer with an address and a cart with one product. Returns the client and the address id.
    private async Task<(HttpClient customer, int addressId)> CustomerWithCartAsync(int productId, int quantity)
    {
        var customer = await _api.CreateNewCustomerAsync();

        var address = await customer.PostAsJsonAsync("/api/addresses", new
        {
            fullName = "Test Customer",
            phone = "9999999999",
            line1 = "1 Test Street",
            city = "Pune",
            state = "MH",
            postalCode = "411001"
        });
        int addressId = (await address.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        var add = await customer.PostAsJsonAsync("/api/cart/items", new { productId, quantity });
        add.EnsureSuccessStatusCode();

        return (customer, addressId);
    }

    private static async Task<HttpResponseMessage> PlaceOrderAsync(HttpClient customer, int addressId, string idempotencyKey)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/orders")
        {
            Content = JsonContent.Create(new { shippingAddressId = addressId })
        };
        request.Headers.Add("Idempotency-Key", idempotencyKey);
        return await customer.SendAsync(request);
    }

    private static string Sign(string body)
    {
        byte[] hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(ApiFixture.WebhookSecret), Encoding.UTF8.GetBytes(body));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    // ---------------- tests ----------------

    [SkippableFact]
    public async Task Same_idempotency_key_twice_creates_only_one_order()
    {
        Skip.IfNot(_api.IsReady, SkipMessage);
        int productId = await GetProductIdAsync(TShirtSku);
        var (customer, addressId) = await CustomerWithCartAsync(productId, 1);
        string key = Guid.NewGuid().ToString();

        // Send both at the SAME moment (like a double click).
        var first = PlaceOrderAsync(customer, addressId, key);
        var second = PlaceOrderAsync(customer, addressId, key);
        var responses = await Task.WhenAll(first, second);

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));

        string number1 = (await responses[0].Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orderNumber").GetString()!;
        string number2 = (await responses[1].Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orderNumber").GetString()!;
        Assert.Equal(number1, number2);

        var myOrders = await customer.GetFromJsonAsync<JsonElement>("/api/orders");
        Assert.Equal(1, myOrders.GetProperty("totalCount").GetInt32());
    }

    [SkippableFact]
    public async Task Cancelling_an_order_gives_the_stock_back()
    {
        Skip.IfNot(_api.IsReady, SkipMessage);
        int productId = await GetProductIdAsync(TShirtSku);
        var (customer, addressId) = await CustomerWithCartAsync(productId, 3);

        int stockBefore = await GetStockAsync(productId);
        var orderResponse = await PlaceOrderAsync(customer, addressId, Guid.NewGuid().ToString());
        int orderId = (await orderResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        Assert.Equal(stockBefore - 3, await GetStockAsync(productId));

        var cancel = await customer.PostAsJsonAsync($"/api/orders/{orderId}/cancel", new { reason = "Test" });

        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);
        Assert.Equal("Cancelled", (await cancel.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());
        Assert.Equal(stockBefore, await GetStockAsync(productId));
    }

    [SkippableFact]
    public async Task Same_webhook_sent_three_times_confirms_the_order_once()
    {
        Skip.IfNot(_api.IsReady, SkipMessage);
        int productId = await GetProductIdAsync(TShirtSku);
        var (customer, addressId) = await CustomerWithCartAsync(productId, 1);
        var order = await (await PlaceOrderAsync(customer, addressId, Guid.NewGuid().ToString())).Content.ReadFromJsonAsync<JsonElement>();
        int orderId = order.GetProperty("id").GetInt32();

        // Start an online payment -> the gateway gives us its order id.
        var payment = await (await customer.PostAsJsonAsync("/api/payments/initiate", new { orderId, method = "Online" }))
            .Content.ReadFromJsonAsync<JsonElement>();
        string gatewayOrderId = payment.GetProperty("gatewayOrderId").GetString()!;
        decimal amount = payment.GetProperty("amount").GetDecimal();

        // The gateway sends the SAME signed event 3 times.
        string body = JsonSerializer.Serialize(new
        {
            eventId = "evt_" + Guid.NewGuid().ToString("N"),
            eventType = "payment.captured",
            gatewayOrderId,
            gatewayPaymentId = "pay_api_test",
            amount
        });
        string signature = Sign(body);

        var webhookClient = _api.CreateClient(); // the gateway is not logged in
        for (int i = 0; i < 3; i++)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, "/api/payments/webhook")
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };
            request.Headers.Add("X-Signature", signature);
            var response = await webhookClient.SendAsync(request);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        // Order confirmed, and "Confirmed" appears only ONCE in its history.
        var details = await customer.GetFromJsonAsync<JsonElement>($"/api/orders/{orderId}");
        Assert.Equal("Confirmed", details.GetProperty("status").GetString());
        int confirmedRows = details.GetProperty("history").EnumerateArray()
            .Count(h => h.GetProperty("status").GetString() == "Confirmed");
        Assert.Equal(1, confirmedRows);
    }

    [SkippableFact]
    public async Task Webhook_with_a_wrong_signature_returns_401()
    {
        Skip.IfNot(_api.IsReady, SkipMessage);
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/payments/webhook")
        {
            Content = new StringContent("{\"eventId\":\"evt_fake\",\"eventType\":\"payment.captured\"}", Encoding.UTF8, "application/json")
        };
        request.Headers.Add("X-Signature", "not-a-real-signature");

        var response = await _api.CreateClient().SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}

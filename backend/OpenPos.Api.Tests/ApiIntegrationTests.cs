using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace OpenPos.Api.Tests;

public class ApiIntegrationTests : IClassFixture<TestWebAppFactory>
{
    private readonly HttpClient _client;

    // A seeded product (Filter Coffee @ ₹40.00 / 4000 paise).
    private const string CoffeeId = "11111111-1111-1111-1111-111111111111";

    public ApiIntegrationTests(TestWebAppFactory factory) => _client = factory.CreateClient();

    private static async Task<JsonElement> Body(HttpResponseMessage res)
    {
        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
        return doc.RootElement.Clone();
    }

    [Fact]
    public async Task Catalog_returns_seeded_products()
    {
        var res = await _client.GetAsync("/api/products");
        res.EnsureSuccessStatusCode();
        var items = await Body(res);
        Assert.True(items.GetArrayLength() >= 5);
    }

    [Fact]
    public async Task Order_computes_subtotal_tax_and_total()
    {
        var res = await _client.PostAsJsonAsync("/api/orders", new
        {
            items = new[] { new { productId = CoffeeId, quantity = 2 } },
            taxRateBps = 1800,
        });
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);

        var order = await Body(res);
        Assert.Equal(8000, order.GetProperty("subtotalMinor").GetInt64());  // 2 × 4000
        Assert.Equal(1440, order.GetProperty("taxMinor").GetInt64());       // 18%
        Assert.Equal(9440, order.GetProperty("totalMinor").GetInt64());
        Assert.Equal("Pending", order.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Full_sandbox_payment_marks_order_paid()
    {
        var create = await _client.PostAsJsonAsync("/api/orders", new
        {
            items = new[] { new { productId = CoffeeId, quantity = 1 } },
            taxRateBps = 0,
        });
        var order = await Body(create);
        var orderId = order.GetProperty("id").GetString();

        var start = await _client.PostAsJsonAsync($"/api/orders/{orderId}/payment",
            new { provider = "sandbox", method = "upi" });
        start.EnsureSuccessStatusCode();
        var providerRef = (await Body(start)).GetProperty("providerRef").GetString();

        var settle = await _client.PostAsJsonAsync($"/api/payments/{providerRef}/simulate",
            new { outcome = "succeeded" });
        settle.EnsureSuccessStatusCode();

        var after = await Body(await _client.GetAsync($"/api/orders/{orderId}"));
        Assert.Equal("Paid", after.GetProperty("status").GetString());
        Assert.Equal("Succeeded", after.GetProperty("payment").GetProperty("status").GetString());
    }

    [Fact]
    public async Task Order_history_lists_created_order()
    {
        var create = await _client.PostAsJsonAsync("/api/orders", new
        {
            items = new[] { new { productId = CoffeeId, quantity = 1 } },
            taxRateBps = 0,
        });
        var number = (await Body(create)).GetProperty("orderNumber").GetString();

        var list = await Body(await _client.GetAsync("/api/orders"));
        var found = list.EnumerateArray().Any(o => o.GetProperty("orderNumber").GetString() == number);
        Assert.True(found);
    }

    [Fact]
    public async Task Creating_product_without_admin_key_is_rejected()
    {
        var res = await _client.PostAsJsonAsync("/api/products", new
        {
            sku = "NOAUTH-1", name = "Nope", description = (string?)null,
            priceMinor = 1000, currency = "INR", stockQty = 5,
        });
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task Creating_product_with_admin_key_succeeds()
    {
        var req = new HttpRequestMessage(HttpMethod.Post, "/api/products")
        {
            Content = JsonContent.Create(new
            {
                sku = "AUTH-1", name = "Allowed", description = (string?)null,
                priceMinor = 2500, currency = "INR", stockQty = 5,
            }),
        };
        req.Headers.Add("X-Admin-Key", TestWebAppFactory.AdminKey);

        var res = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
    }

    [Fact]
    public async Task Catalog_read_needs_no_admin_key()
    {
        var res = await _client.GetAsync("/api/products");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [Fact]
    public async Task Providers_list_contains_sandbox()
    {
        var list = await Body(await _client.GetAsync("/api/payment-providers"));
        var names = list.EnumerateArray().Select(e => e.GetString()).ToList();
        Assert.Contains("sandbox", names);
    }
}

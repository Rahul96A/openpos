using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace OpenPos.Api.Payments;

public class PluralOptions
{
    /// <summary>UAT/sandbox by default; set to the production host to go live.</summary>
    public string BaseUrl { get; set; } = "https://pluraluat.v2.pinepg.in";
    public string? ClientId { get; set; }
    public string? ClientSecret { get; set; }

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(ClientId) && !string.IsNullOrWhiteSpace(ClientSecret);
}

/// <summary>
/// Real gateway integration for Pine Labs' official <b>Plural</b> Online APIs
/// (the documented, supported merchant integration — not a reverse-engineered
/// one). Flow:
///   1. OAuth2 client-credentials token  (POST /api/auth/v1/token)
///   2. Create order                     (POST /api/pay/v1/orders) -> checkout_url
///   3. Authoritative status fetch        (GET  /api/pay/v1/orders/{order_id})
///
/// Status is always confirmed by an authenticated server-to-server fetch, so
/// the outcome never depends on trusting a redirect or webhook body. Only
/// registered when UAT/live credentials are present.
/// </summary>
public class PluralPaymentProvider : IPaymentProvider
{
    private readonly PluralOptions _opt;
    private readonly IHttpClientFactory _http;
    private readonly ILogger<PluralPaymentProvider> _log;

    // Cached bearer token (the provider is a singleton).
    private readonly SemaphoreSlim _tokenLock = new(1, 1);
    private string? _token;
    private DateTimeOffset _tokenExpiry = DateTimeOffset.MinValue;

    public PluralPaymentProvider(PluralOptions opt, IHttpClientFactory http, ILogger<PluralPaymentProvider> log)
    {
        _opt = opt;
        _http = http;
        _log = log;
    }

    public string Name => "plural";

    public async Task<PaymentInitResult> InitiateAsync(PaymentRequest request, CancellationToken ct = default)
    {
        if (request.AmountMinor <= 0)
            return new PaymentInitResult(false, "", null, "Amount must be positive.");

        try
        {
            var token = await GetTokenAsync(ct);
            using var client = NewClient(token);

            var body = new
            {
                merchant_order_reference = $"OPENPOS-{request.OrderId:N}",
                order_amount = new { value = request.AmountMinor, currency = request.Currency },
                callback_url = request.ReturnUrl,
                failure_callback_url = request.ReturnUrl,
            };

            using var req = new HttpRequestMessage(HttpMethod.Post, "/api/pay/v1/orders")
            {
                Content = JsonContent.Create(body),
            };
            req.Headers.Add("Request-ID", Guid.NewGuid().ToString());
            req.Headers.Add("Request-Timestamp", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString());

            using var res = await client.SendAsync(req, ct);
            var json = await res.Content.ReadAsStringAsync(ct);
            if (!res.IsSuccessStatusCode)
                return new PaymentInitResult(false, "", null, $"Plural create-order failed ({(int)res.StatusCode}): {json}");

            using var doc = JsonDocument.Parse(json);
            var orderId = GetString(doc.RootElement, "order_id");
            var checkoutUrl = GetString(doc.RootElement, "checkout_url");
            if (orderId is null)
                return new PaymentInitResult(false, "", null, "Plural response had no order_id.");

            return new PaymentInitResult(true, orderId, checkoutUrl, null);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Plural order creation failed");
            return new PaymentInitResult(false, "", null, $"Plural error: {ex.Message}");
        }
    }

    public async Task<PaymentStatusResult> GetStatusAsync(string providerRef, CancellationToken ct = default)
    {
        try
        {
            var token = await GetTokenAsync(ct);
            using var client = NewClient(token);

            using var res = await client.GetAsync($"/api/pay/v1/orders/{Uri.EscapeDataString(providerRef)}", ct);
            var json = await res.Content.ReadAsStringAsync(ct);
            if (!res.IsSuccessStatusCode)
                return new PaymentStatusResult(false, PaymentOutcome.Pending, $"Plural fetch failed ({(int)res.StatusCode}): {json}");

            using var doc = JsonDocument.Parse(json);
            var status = GetString(doc.RootElement, "status");
            return new PaymentStatusResult(true, MapStatus(status), null);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Plural order fetch failed");
            return new PaymentStatusResult(false, PaymentOutcome.Pending, $"Plural error: {ex.Message}");
        }
    }

    /// <summary>Map a Plural order status onto our provider-neutral outcome.</summary>
    public static PaymentOutcome MapStatus(string? status) => status?.ToUpperInvariant() switch
    {
        "AUTHORIZED" or "PROCESSED" => PaymentOutcome.Succeeded,
        "FAILED" => PaymentOutcome.Failed,
        "CANCELLED" => PaymentOutcome.Cancelled,
        _ => PaymentOutcome.Pending, // CREATED, PENDING, ATTEMPTED, refunds
    };

    private HttpClient NewClient(string token)
    {
        var client = _http.CreateClient("plural");
        client.BaseAddress = new Uri(_opt.BaseUrl);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private async Task<string> GetTokenAsync(CancellationToken ct)
    {
        if (_token is not null && DateTimeOffset.UtcNow < _tokenExpiry)
            return _token;

        await _tokenLock.WaitAsync(ct);
        try
        {
            if (_token is not null && DateTimeOffset.UtcNow < _tokenExpiry)
                return _token;

            var client = _http.CreateClient("plural");
            client.BaseAddress = new Uri(_opt.BaseUrl);

            var body = new
            {
                client_id = _opt.ClientId,
                client_secret = _opt.ClientSecret,
                grant_type = "client_credentials",
            };
            using var res = await client.PostAsJsonAsync("/api/auth/v1/token", body, ct);
            var json = await res.Content.ReadAsStringAsync(ct);
            res.EnsureSuccessStatusCode();

            using var doc = JsonDocument.Parse(json);
            var token = GetString(doc.RootElement, "access_token")
                        ?? throw new InvalidOperationException("Plural token response had no access_token.");
            var expiresIn = GetInt(doc.RootElement, "expires_in") ?? 3600;

            _token = token;
            // Refresh a minute early to avoid races against expiry.
            _tokenExpiry = DateTimeOffset.UtcNow.AddSeconds(Math.Max(60, expiresIn - 60));
            return token;
        }
        finally
        {
            _tokenLock.Release();
        }
    }

    // Plural sometimes nests the payload under "data"; check both.
    private static string? GetString(JsonElement root, string name)
    {
        if (root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String)
            return v.GetString();
        if (root.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object &&
            data.TryGetProperty(name, out var dv) && dv.ValueKind == JsonValueKind.String)
            return dv.GetString();
        return null;
    }

    private static int? GetInt(JsonElement root, string name)
    {
        if (root.TryGetProperty(name, out var v) && v.TryGetInt32(out var i)) return i;
        if (root.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object &&
            data.TryGetProperty(name, out var dv) && dv.TryGetInt32(out var di)) return di;
        return null;
    }
}

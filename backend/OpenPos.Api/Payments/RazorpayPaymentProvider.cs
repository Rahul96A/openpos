using Razorpay.Api;

namespace OpenPos.Api.Payments;

public class RazorpayOptions
{
    public string? KeyId { get; set; }
    public string? KeySecret { get; set; }
    public string? WebhookSecret { get; set; }

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(KeyId) && !string.IsNullOrWhiteSpace(KeySecret);
}

/// <summary>
/// Real gateway integration using the official Razorpay .NET SDK and
/// Razorpay <b>Payment Links</b>. InitiateAsync creates a hosted payment
/// link (works with Razorpay <b>test</b> keys) and returns its short URL;
/// the customer pays on Razorpay's page. The outcome arrives via the
/// webhook (preferred) or by polling GetStatusAsync.
///
/// Only registered when test/live keys are present in configuration, so the
/// app still runs out of the box on the sandbox provider alone.
/// </summary>
public class RazorpayPaymentProvider : IPaymentProvider
{
    private readonly RazorpayClient _client;
    private readonly ILogger<RazorpayPaymentProvider> _log;

    public RazorpayPaymentProvider(RazorpayOptions options, ILogger<RazorpayPaymentProvider> log)
    {
        _client = new RazorpayClient(options.KeyId, options.KeySecret);
        _log = log;
    }

    public string Name => "razorpay";

    public async Task<PaymentInitResult> InitiateAsync(PaymentRequest request, CancellationToken ct = default)
    {
        if (request.AmountMinor <= 0)
            return new PaymentInitResult(false, "", null, "Amount must be positive.");

        var data = new Dictionary<string, object>
        {
            ["amount"] = request.AmountMinor,                  // paise
            ["currency"] = request.Currency,
            ["accept_partial"] = false,
            ["reference_id"] = Guid.NewGuid().ToString("N")[..16], // unique per link
            ["description"] = $"OpenPOS order {request.OrderId}",
            ["notes"] = new Dictionary<string, object> { ["order_id"] = request.OrderId.ToString() },
        };

        if (!string.IsNullOrWhiteSpace(request.ReturnUrl))
        {
            data["callback_url"] = request.ReturnUrl;
            data["callback_method"] = "get";
        }
        if (!string.IsNullOrWhiteSpace(request.CustomerEmail))
        {
            data["customer"] = new Dictionary<string, object> { ["email"] = request.CustomerEmail };
            data["notify"] = new Dictionary<string, object> { ["email"] = true, ["sms"] = false };
        }

        try
        {
            // The SDK is synchronous; keep it off the request thread.
            var link = await Task.Run(() => _client.PaymentLink.Create(data), ct);
            string id = link["id"].ToString();
            string shortUrl = link["short_url"].ToString();
            return new PaymentInitResult(true, id, shortUrl, null);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Razorpay payment link creation failed");
            return new PaymentInitResult(false, "", null, $"Razorpay error: {ex.Message}");
        }
    }

    public async Task<PaymentStatusResult> GetStatusAsync(string providerRef, CancellationToken ct = default)
    {
        try
        {
            var link = await Task.Run(() => _client.PaymentLink.Fetch(providerRef), ct);
            var status = link["status"].ToString();
            return new PaymentStatusResult(true, MapStatus(status), null);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Razorpay payment link fetch failed");
            return new PaymentStatusResult(false, PaymentOutcome.Pending, $"Razorpay error: {ex.Message}");
        }
    }

    /// <summary>Map a Razorpay payment-link status onto our provider-neutral outcome.</summary>
    public static PaymentOutcome MapStatus(string? status) => status switch
    {
        "paid" => PaymentOutcome.Succeeded,
        "cancelled" => PaymentOutcome.Cancelled,
        "expired" => PaymentOutcome.Failed,
        _ => PaymentOutcome.Pending, // "created", "partially_paid"
    };
}

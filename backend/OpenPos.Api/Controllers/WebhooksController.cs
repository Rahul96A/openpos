using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using OpenPos.Api.Payments;
using Razorpay.Api;

namespace OpenPos.Api.Controllers;

[ApiController]
[Route("api/webhooks")]
public class WebhooksController : ControllerBase
{
    private readonly RazorpayOptions _razorpay;
    private readonly PaymentReconciler _reconciler;
    private readonly PaymentProviderRegistry _registry;
    private readonly ILogger<WebhooksController> _log;

    public WebhooksController(RazorpayOptions razorpay, PaymentReconciler reconciler,
        PaymentProviderRegistry registry, ILogger<WebhooksController> log)
    {
        _razorpay = razorpay;
        _reconciler = reconciler;
        _registry = registry;
        _log = log;
    }

    /// <summary>
    /// Razorpay webhook endpoint. Verifies the <c>X-Razorpay-Signature</c>
    /// header against the raw body using the configured webhook secret, then
    /// reconciles the matching payment. Configure this URL and secret in the
    /// Razorpay dashboard (Settings → Webhooks) for events
    /// payment_link.paid / payment_link.cancelled / payment_link.expired.
    /// </summary>
    [HttpPost("razorpay")]
    public async Task<IActionResult> Razorpay(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(_razorpay.WebhookSecret))
            return StatusCode(503, "Razorpay webhook secret is not configured.");

        // Read the raw body exactly as sent; signature covers these bytes.
        string body;
        using (var reader = new StreamReader(Request.Body))
            body = await reader.ReadToEndAsync(ct);

        var signature = Request.Headers["X-Razorpay-Signature"].FirstOrDefault();
        if (string.IsNullOrEmpty(signature))
            return BadRequest("Missing X-Razorpay-Signature header.");

        try
        {
            // Throws SignatureVerificationError on mismatch.
            Utils.verifyWebhookSignature(body, signature, _razorpay.WebhookSecret);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Rejected Razorpay webhook with bad signature");
            return Unauthorized("Invalid signature.");
        }

        // Parse just what we need: the event name and the payment-link id.
        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;
        var eventName = root.TryGetProperty("event", out var ev) ? ev.GetString() : null;

        if (!TryGetPaymentLinkId(root, out var linkId) || linkId is null)
        {
            _log.LogInformation("Razorpay webhook '{Event}' had no payment_link id; ignored.", eventName);
            return Ok(); // ack so Razorpay stops retrying
        }

        var outcome = eventName switch
        {
            "payment_link.paid" => PaymentOutcome.Succeeded,
            "payment_link.cancelled" => PaymentOutcome.Cancelled,
            "payment_link.expired" => PaymentOutcome.Failed,
            _ => (PaymentOutcome?)null
        };

        if (outcome is null)
            return Ok(); // event we don't act on; acknowledge anyway

        var payment = await _reconciler.ApplyByRefAsync(
            linkId, outcome.Value,
            outcome == PaymentOutcome.Failed ? "Payment link expired." : null, ct);

        if (payment is null)
            _log.LogWarning("Razorpay webhook referenced unknown payment link {LinkId}", linkId);

        return Ok();
    }

    /// <summary>
    /// Pine Labs Plural webhook. Rather than trusting the body (Plural's
    /// webhook-signature scheme is not publicly documented), this treats the
    /// call as a "something changed" ping: it extracts the order id and then
    /// asks Plural for the authoritative status over an authenticated
    /// server-to-server call before reconciling. A spoofed webhook therefore
    /// cannot mark an order paid.
    /// </summary>
    [HttpPost("plural")]
    public async Task<IActionResult> Plural(CancellationToken ct)
    {
        IPaymentProvider provider;
        try { provider = _registry.Resolve("plural"); }
        catch (InvalidOperationException) { return StatusCode(503, "Plural provider is not configured."); }

        string body;
        using (var reader = new StreamReader(Request.Body))
            body = await reader.ReadToEndAsync(ct);

        string? orderId;
        try
        {
            using var doc = JsonDocument.Parse(body);
            orderId = FindFirstString(doc.RootElement, "order_id");
        }
        catch (JsonException)
        {
            return BadRequest("Body is not valid JSON.");
        }

        if (orderId is null)
        {
            _log.LogInformation("Plural webhook had no order_id; ignored.");
            return Ok();
        }

        // Authoritative: confirm status directly with Plural.
        var status = await provider.GetStatusAsync(orderId, ct);
        if (!status.Ok)
        {
            _log.LogWarning("Plural webhook: could not confirm status for {OrderId}", orderId);
            return Ok(); // ack; a later ping or the poll endpoint will catch up
        }

        var payment = await _reconciler.ApplyByRefAsync(
            orderId, status.Outcome,
            status.Outcome == PaymentOutcome.Failed ? "Plural reported payment failure." : null, ct);

        if (payment is null)
            _log.LogWarning("Plural webhook referenced unknown order {OrderId}", orderId);

        return Ok();
    }

    /// <summary>Depth-first search for the first string property with the given name.</summary>
    private static string? FindFirstString(JsonElement el, string name)
    {
        switch (el.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var prop in el.EnumerateObject())
                {
                    if (prop.Name == name && prop.Value.ValueKind == JsonValueKind.String)
                        return prop.Value.GetString();
                    var nested = FindFirstString(prop.Value, name);
                    if (nested is not null) return nested;
                }
                break;
            case JsonValueKind.Array:
                foreach (var item in el.EnumerateArray())
                {
                    var nested = FindFirstString(item, name);
                    if (nested is not null) return nested;
                }
                break;
        }
        return null;
    }

    private static bool TryGetPaymentLinkId(JsonElement root, out string? id)
    {
        id = null;
        if (root.TryGetProperty("payload", out var payload) &&
            payload.TryGetProperty("payment_link", out var pl) &&
            pl.TryGetProperty("entity", out var entity) &&
            entity.TryGetProperty("id", out var idEl))
        {
            id = idEl.GetString();
            return id is not null;
        }
        return false;
    }
}

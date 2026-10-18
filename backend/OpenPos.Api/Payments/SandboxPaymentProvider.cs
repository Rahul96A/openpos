using System.Collections.Concurrent;

namespace OpenPos.Api.Payments;

/// <summary>
/// A self-contained fake gateway for local development and tests. It issues
/// a reference, holds the intent in memory as "Pending", and lets the caller
/// drive the outcome explicitly via <see cref="Settle"/> (simulating what a
/// real gateway's webhook would do). Nothing leaves the process; no real
/// money moves.
///
/// Swap this out by registering a real <see cref="IPaymentProvider"/> that
/// talks to an official gateway SDK — the rest of the app is unchanged.
/// </summary>
public class SandboxPaymentProvider : IPaymentProvider
{
    private readonly ConcurrentDictionary<string, PaymentOutcome> _intents = new();

    public string Name => "sandbox";

    public Task<PaymentInitResult> InitiateAsync(PaymentRequest request, CancellationToken ct = default)
    {
        if (request.AmountMinor <= 0)
            return Task.FromResult(new PaymentInitResult(false, "", null, "Amount must be positive."));

        var reference = $"sbx_{Guid.NewGuid():N}";
        _intents[reference] = PaymentOutcome.Pending;

        // A real gateway would return a hosted checkout URL here. We point at
        // our own simulated checkout page served by the frontend.
        var checkoutUrl = request.ReturnUrl is null
            ? null
            : $"{request.ReturnUrl}?ref={reference}";

        return Task.FromResult(new PaymentInitResult(true, reference, checkoutUrl, null));
    }

    public Task<PaymentStatusResult> GetStatusAsync(string providerRef, CancellationToken ct = default)
    {
        if (!_intents.TryGetValue(providerRef, out var outcome))
            return Task.FromResult(new PaymentStatusResult(false, PaymentOutcome.Failed, "Unknown reference."));

        return Task.FromResult(new PaymentStatusResult(true, outcome, null));
    }

    /// <summary>
    /// Test-only hook that simulates the gateway settling an intent, the way
    /// a webhook callback would in production.
    /// </summary>
    public bool Settle(string providerRef, PaymentOutcome outcome)
    {
        if (!_intents.ContainsKey(providerRef)) return false;
        _intents[providerRef] = outcome;
        return true;
    }
}

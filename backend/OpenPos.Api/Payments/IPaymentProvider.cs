namespace OpenPos.Api.Payments;

/// <summary>
/// Abstraction over a payment gateway. Concrete providers (sandbox today;
/// Razorpay, Stripe, Pine Labs Plural, a UPI PSP, etc. later) implement this.
///
/// The design deliberately mirrors how real hosted gateways work:
///   1. <see cref="InitiateAsync"/> creates an intent and returns a reference
///      plus (optionally) a redirect/checkout URL the customer is sent to.
///   2. The gateway later reports the outcome via webhook or polling, which
///      the host app reconciles with <see cref="GetStatusAsync"/>.
///
/// No provider ever receives raw card data through this interface.
/// </summary>
public interface IPaymentProvider
{
    /// <summary>Lower-case provider key, e.g. "sandbox", "razorpay".</summary>
    string Name { get; }

    Task<PaymentInitResult> InitiateAsync(PaymentRequest request, CancellationToken ct = default);

    Task<PaymentStatusResult> GetStatusAsync(string providerRef, CancellationToken ct = default);
}

public record PaymentRequest(
    Guid OrderId,
    long AmountMinor,
    string Currency,
    string? Method,
    string? CustomerEmail,
    string? ReturnUrl);

public record PaymentInitResult(
    bool Ok,
    string ProviderRef,
    string? CheckoutUrl,
    string? Error);

public record PaymentStatusResult(
    bool Ok,
    PaymentOutcome Outcome,
    string? Error);

public enum PaymentOutcome
{
    Pending = 0,
    Succeeded = 1,
    Failed = 2,
    Cancelled = 3
}

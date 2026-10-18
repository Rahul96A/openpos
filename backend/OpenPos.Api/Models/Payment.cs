namespace OpenPos.Api.Models;

public enum PaymentStatus
{
    Initiated = 0,
    Succeeded = 1,
    Failed = 2,
    Cancelled = 3
}

/// <summary>
/// A payment attempt against an order. This record is provider-agnostic:
/// <see cref="Provider"/> names the gateway (e.g. "sandbox", "razorpay")
/// and <see cref="ProviderRef"/> holds that gateway's own transaction id.
///
/// NOTE: no card data, PANs, or credentials are ever stored here. Real
/// gateways handle sensitive data on their own hosted/tokenized flows.
/// </summary>
public class Payment
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid OrderId { get; set; }
    public Order? Order { get; set; }

    public string Provider { get; set; } = "sandbox";

    /// <summary>The gateway's own reference / transaction id.</summary>
    public string? ProviderRef { get; set; }

    public PaymentStatus Status { get; set; } = PaymentStatus.Initiated;

    public long AmountMinor { get; set; }
    public string Currency { get; set; } = "INR";

    public string? Method { get; set; }        // e.g. "upi", "card", "cash"
    public string? FailureReason { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

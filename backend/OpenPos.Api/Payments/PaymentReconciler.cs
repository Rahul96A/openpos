using Microsoft.EntityFrameworkCore;
using OpenPos.Api.Data;
using OpenPos.Api.Models;

namespace OpenPos.Api.Payments;

/// <summary>
/// Single source of truth for turning a gateway outcome into a persisted
/// change on a <see cref="Payment"/> and its <see cref="Order"/>. Used by
/// both the polling endpoint and the webhook so the mapping lives in one
/// place and stays idempotent.
/// </summary>
public class PaymentReconciler
{
    private readonly PosDbContext _db;
    public PaymentReconciler(PosDbContext db) => _db = db;

    /// <summary>Look up a payment by its gateway reference and apply an outcome.</summary>
    public async Task<Payment?> ApplyByRefAsync(
        string providerRef, PaymentOutcome outcome, string? failureReason, CancellationToken ct = default)
    {
        var payment = await _db.Payments
            .Include(p => p.Order)
            .FirstOrDefaultAsync(p => p.ProviderRef == providerRef, ct);
        if (payment is null) return null;

        await ApplyAsync(payment, outcome, failureReason, ct);
        return payment;
    }

    /// <summary>Apply an outcome to a loaded payment (must include its Order).</summary>
    public async Task ApplyAsync(
        Payment payment, PaymentOutcome outcome, string? failureReason, CancellationToken ct = default)
    {
        var (payStatus, orderStatus) = outcome switch
        {
            PaymentOutcome.Succeeded => (PaymentStatus.Succeeded, OrderStatus.Paid),
            PaymentOutcome.Failed => (PaymentStatus.Failed, OrderStatus.Pending),
            PaymentOutcome.Cancelled => (PaymentStatus.Cancelled, OrderStatus.Pending),
            _ => (PaymentStatus.Initiated, OrderStatus.Pending)
        };

        if (payment.Status == payStatus) return; // idempotent: no-op on repeat

        payment.Status = payStatus;
        payment.FailureReason = failureReason;
        payment.UpdatedAt = DateTimeOffset.UtcNow;
        if (payment.Order is not null) payment.Order.Status = orderStatus;

        await _db.SaveChangesAsync(ct);
    }
}

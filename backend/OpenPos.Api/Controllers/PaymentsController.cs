using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OpenPos.Api.Data;
using OpenPos.Api.Dtos;
using OpenPos.Api.Models;
using OpenPos.Api.Payments;

namespace OpenPos.Api.Controllers;

[ApiController]
[Route("api")]
public class PaymentsController : ControllerBase
{
    private readonly PosDbContext _db;
    private readonly PaymentProviderRegistry _registry;

    public PaymentsController(PosDbContext db, PaymentProviderRegistry registry)
    {
        _db = db;
        _registry = registry;
    }

    /// <summary>List payment providers registered in this deployment.</summary>
    [HttpGet("payment-providers")]
    public ActionResult<IEnumerable<string>> Providers() => Ok(_registry.Available);

    /// <summary>
    /// Start a payment for an order. Creates the gateway intent and a local
    /// Payment record in "Initiated" state, returning any checkout URL.
    /// </summary>
    [HttpPost("orders/{orderId:guid}/payment")]
    public async Task<ActionResult<StartPaymentResponse>> Start(Guid orderId, StartPaymentRequest req)
    {
        var order = await _db.Orders
            .Include(o => o.Payment)
            .FirstOrDefaultAsync(o => o.Id == orderId);
        if (order is null) return NotFound("Order not found.");
        if (order.Status == OrderStatus.Paid) return Conflict("Order is already paid.");
        if (order.Payment is { Status: PaymentStatus.Succeeded }) return Conflict("Order already has a successful payment.");

        IPaymentProvider provider;
        try { provider = _registry.Resolve(req.Provider); }
        catch (InvalidOperationException ex) { return BadRequest(ex.Message); }

        var init = await provider.InitiateAsync(new PaymentRequest(
            order.Id, order.TotalMinor, order.Currency, req.Method, req.CustomerEmail, req.ReturnUrl));

        if (!init.Ok)
            return BadRequest(init.Error ?? "Payment could not be initiated.");

        // Reuse an existing non-successful payment row, or create a fresh one.
        var payment = order.Payment ?? new Payment { OrderId = order.Id };
        payment.Provider = provider.Name;
        payment.ProviderRef = init.ProviderRef;
        payment.Status = PaymentStatus.Initiated;
        payment.AmountMinor = order.TotalMinor;
        payment.Currency = order.Currency;
        payment.Method = req.Method;
        payment.FailureReason = null;
        payment.UpdatedAt = DateTimeOffset.UtcNow;

        if (order.Payment is null) _db.Payments.Add(payment);
        await _db.SaveChangesAsync();

        return Ok(new StartPaymentResponse(
            payment.Id, provider.Name, init.ProviderRef, payment.Status.ToString(), init.CheckoutUrl));
    }

    /// <summary>
    /// Reconcile a payment with its gateway and return the current state.
    /// In production this is driven by the gateway's webhook; here it also
    /// serves as a poll endpoint.
    /// </summary>
    [HttpGet("payments/{providerRef}")]
    public async Task<ActionResult<PaymentDto>> Status(string providerRef)
    {
        var payment = await _db.Payments
            .Include(p => p.Order)
            .FirstOrDefaultAsync(p => p.ProviderRef == providerRef);
        if (payment is null) return NotFound("Payment not found.");

        var provider = _registry.Resolve(payment.Provider);
        var status = await provider.GetStatusAsync(providerRef);
        if (status.Ok) await ApplyOutcomeAsync(payment, status.Outcome, null);

        return Ok(PaymentDto.From(payment));
    }

    /// <summary>
    /// SANDBOX ONLY: simulate the gateway settling a payment, standing in for
    /// the webhook a real provider would send. Rejected for other providers.
    /// </summary>
    [HttpPost("payments/{providerRef}/simulate")]
    public async Task<ActionResult<PaymentDto>> Simulate(string providerRef, SimulatePaymentRequest req)
    {
        var payment = await _db.Payments
            .Include(p => p.Order)
            .FirstOrDefaultAsync(p => p.ProviderRef == providerRef);
        if (payment is null) return NotFound("Payment not found.");

        var resolved = _registry.Resolve(payment.Provider);
        if (resolved is not SandboxPaymentProvider sandbox)
            return BadRequest("Simulation is only available for the sandbox provider.");

        var outcome = req.Outcome?.Trim().ToLowerInvariant() switch
        {
            "succeeded" => PaymentOutcome.Succeeded,
            "failed" => PaymentOutcome.Failed,
            "cancelled" => PaymentOutcome.Cancelled,
            _ => (PaymentOutcome?)null
        };
        if (outcome is null)
            return BadRequest("Outcome must be one of: succeeded, failed, cancelled.");

        if (!sandbox.Settle(providerRef, outcome.Value))
            return NotFound("Gateway has no such intent.");

        await ApplyOutcomeAsync(payment, outcome.Value,
            outcome == PaymentOutcome.Failed ? "Declined in sandbox simulation." : null);

        return Ok(PaymentDto.From(payment));
    }

    /// <summary>Map a gateway outcome onto the payment and its order, then persist.</summary>
    private async Task ApplyOutcomeAsync(Payment payment, PaymentOutcome outcome, string? failureReason)
    {
        var (payStatus, orderStatus) = outcome switch
        {
            PaymentOutcome.Succeeded => (PaymentStatus.Succeeded, OrderStatus.Paid),
            PaymentOutcome.Failed => (PaymentStatus.Failed, OrderStatus.Pending),
            PaymentOutcome.Cancelled => (PaymentStatus.Cancelled, OrderStatus.Pending),
            _ => (PaymentStatus.Initiated, OrderStatus.Pending)
        };

        if (payment.Status == payStatus) return; // idempotent

        payment.Status = payStatus;
        payment.FailureReason = failureReason;
        payment.UpdatedAt = DateTimeOffset.UtcNow;
        if (payment.Order is not null) payment.Order.Status = orderStatus;

        await _db.SaveChangesAsync();
    }
}

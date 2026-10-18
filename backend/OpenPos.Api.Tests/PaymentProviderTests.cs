using OpenPos.Api.Payments;
using Xunit;

namespace OpenPos.Api.Tests;

public class PaymentProviderTests
{
    [Theory]
    [InlineData("paid", PaymentOutcome.Succeeded)]
    [InlineData("cancelled", PaymentOutcome.Cancelled)]
    [InlineData("expired", PaymentOutcome.Failed)]
    [InlineData("created", PaymentOutcome.Pending)]
    [InlineData("partially_paid", PaymentOutcome.Pending)]
    public void Razorpay_maps_link_status(string status, PaymentOutcome expected)
        => Assert.Equal(expected, RazorpayPaymentProvider.MapStatus(status));

    [Theory]
    [InlineData("AUTHORIZED", PaymentOutcome.Succeeded)]
    [InlineData("PROCESSED", PaymentOutcome.Succeeded)]
    [InlineData("FAILED", PaymentOutcome.Failed)]
    [InlineData("CANCELLED", PaymentOutcome.Cancelled)]
    [InlineData("CREATED", PaymentOutcome.Pending)]
    [InlineData("PENDING", PaymentOutcome.Pending)]
    [InlineData("authorized", PaymentOutcome.Succeeded)] // case-insensitive
    public void Plural_maps_order_status(string status, PaymentOutcome expected)
        => Assert.Equal(expected, PluralPaymentProvider.MapStatus(status));

    [Fact]
    public async Task Sandbox_initiates_then_settles()
    {
        var sut = new SandboxPaymentProvider();
        var init = await sut.InitiateAsync(new PaymentRequest(
            Guid.NewGuid(), 10000, "INR", "upi", null, "http://localhost/return"));

        Assert.True(init.Ok);
        Assert.StartsWith("sbx_", init.ProviderRef);

        var before = await sut.GetStatusAsync(init.ProviderRef);
        Assert.Equal(PaymentOutcome.Pending, before.Outcome);

        Assert.True(sut.Settle(init.ProviderRef, PaymentOutcome.Succeeded));
        var after = await sut.GetStatusAsync(init.ProviderRef);
        Assert.Equal(PaymentOutcome.Succeeded, after.Outcome);
    }

    [Fact]
    public async Task Sandbox_rejects_non_positive_amount()
    {
        var sut = new SandboxPaymentProvider();
        var init = await sut.InitiateAsync(new PaymentRequest(Guid.NewGuid(), 0, "INR", null, null, null));
        Assert.False(init.Ok);
    }

    [Fact]
    public async Task Sandbox_unknown_reference_is_not_ok()
    {
        var sut = new SandboxPaymentProvider();
        var status = await sut.GetStatusAsync("sbx_does_not_exist");
        Assert.False(status.Ok);
    }
}

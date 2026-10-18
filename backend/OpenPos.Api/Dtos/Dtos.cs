using OpenPos.Api.Models;

namespace OpenPos.Api.Dtos;

// ---- Products ----
public record ProductDto(Guid Id, string Sku, string Name, string? Description,
    long PriceMinor, string Currency, int StockQty, bool IsActive)
{
    public static ProductDto From(Product p) =>
        new(p.Id, p.Sku, p.Name, p.Description, p.PriceMinor, p.Currency, p.StockQty, p.IsActive);
}

public record CreateProductRequest(string Sku, string Name, string? Description,
    long PriceMinor, string Currency, int StockQty);

public record UpdateProductRequest(string Sku, string Name, string? Description,
    long PriceMinor, string Currency, int StockQty, bool IsActive);

// ---- Orders ----
public record CreateOrderLine(Guid ProductId, int Quantity);

public record CreateOrderRequest(List<CreateOrderLine> Items, int? TaxRateBps);

public record OrderItemDto(Guid ProductId, string Name, long UnitPriceMinor, int Quantity, long LineTotalMinor);

public record OrderDto(Guid Id, string OrderNumber, string Status, string Currency,
    long SubtotalMinor, long TaxMinor, long TotalMinor, int TaxRateBps,
    DateTimeOffset CreatedAt, List<OrderItemDto> Items, PaymentDto? Payment)
{
    public static OrderDto From(Order o) => new(
        o.Id, o.OrderNumber, o.Status.ToString(), o.Currency,
        o.SubtotalMinor, o.TaxMinor, o.TotalMinor, o.TaxRateBps, o.CreatedAt,
        o.Items.Select(i => new OrderItemDto(i.ProductId, i.NameSnapshot, i.UnitPriceMinor, i.Quantity, i.LineTotalMinor)).ToList(),
        o.Payment is null ? null : PaymentDto.From(o.Payment));
}

public record OrderSummaryDto(Guid Id, string OrderNumber, string Status, string Currency,
    long TotalMinor, int ItemCount, string? PaymentStatus, DateTimeOffset CreatedAt);

// ---- Payments ----
public record StartPaymentRequest(string? Provider, string? Method, string? CustomerEmail, string? ReturnUrl);

public record StartPaymentResponse(Guid PaymentId, string Provider, string ProviderRef,
    string Status, string? CheckoutUrl);

public record SimulatePaymentRequest(string Outcome); // "succeeded" | "failed" | "cancelled"

public record PaymentDto(Guid Id, string Provider, string? ProviderRef, string Status,
    long AmountMinor, string Currency, string? Method, string? FailureReason, DateTimeOffset UpdatedAt)
{
    public static PaymentDto From(Payment p) =>
        new(p.Id, p.Provider, p.ProviderRef, p.Status.ToString(), p.AmountMinor,
            p.Currency, p.Method, p.FailureReason, p.UpdatedAt);
}

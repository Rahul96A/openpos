namespace OpenPos.Api.Models;

public enum OrderStatus
{
    Pending = 0,
    Paid = 1,
    Cancelled = 2,
    Refunded = 3
}

/// <summary>
/// A customer order / bill. Totals are denormalized snapshots computed at
/// creation time so that later catalog price changes never alter a past bill.
/// </summary>
public class Order
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Human-friendly bill number, e.g. "ORD-20261018-0001".</summary>
    public string OrderNumber { get; set; } = string.Empty;

    public OrderStatus Status { get; set; } = OrderStatus.Pending;
    public string Currency { get; set; } = "INR";

    public long SubtotalMinor { get; set; }
    public long TaxMinor { get; set; }
    public long TotalMinor { get; set; }

    /// <summary>Tax rate applied, in basis points (e.g. 1800 = 18%).</summary>
    public int TaxRateBps { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public List<OrderItem> Items { get; set; } = new();
    public Payment? Payment { get; set; }
}

public class OrderItem
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid OrderId { get; set; }
    public Order? Order { get; set; }

    public Guid ProductId { get; set; }

    /// <summary>Name captured at sale time, independent of later catalog edits.</summary>
    public string NameSnapshot { get; set; } = string.Empty;

    public long UnitPriceMinor { get; set; }
    public int Quantity { get; set; }
    public long LineTotalMinor { get; set; }
}

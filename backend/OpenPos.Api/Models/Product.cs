namespace OpenPos.Api.Models;

/// <summary>
/// A sellable item in the catalog. Monetary amounts are stored in the
/// smallest currency unit (paise for INR, cents for USD) as a long to
/// avoid floating-point rounding errors in financial calculations.
/// </summary>
public class Product
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Sku { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }

    /// <summary>Unit price in the smallest currency unit (e.g. paise).</summary>
    public long PriceMinor { get; set; }

    public string Currency { get; set; } = "INR";

    public int StockQty { get; set; }
    public bool IsActive { get; set; } = true;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

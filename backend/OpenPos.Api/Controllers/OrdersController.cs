using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OpenPos.Api.Data;
using OpenPos.Api.Dtos;
using OpenPos.Api.Models;

namespace OpenPos.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class OrdersController : ControllerBase
{
    private readonly PosDbContext _db;
    public OrdersController(PosDbContext db) => _db = db;

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<OrderDto>> Get(Guid id)
    {
        var order = await _db.Orders
            .Include(o => o.Items)
            .Include(o => o.Payment)
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == id);
        return order is null ? NotFound() : Ok(OrderDto.From(order));
    }

    /// <summary>
    /// Create an order from a set of product lines. Prices and names are
    /// snapshotted at creation; tax is applied on the subtotal.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<OrderDto>> Create(CreateOrderRequest req)
    {
        if (req.Items is null || req.Items.Count == 0)
            return BadRequest("An order needs at least one item.");

        // Collapse duplicate product lines and validate quantities.
        var wanted = new Dictionary<Guid, int>();
        foreach (var line in req.Items)
        {
            if (line.Quantity <= 0)
                return BadRequest($"Quantity for product {line.ProductId} must be positive.");
            wanted[line.ProductId] = wanted.GetValueOrDefault(line.ProductId) + line.Quantity;
        }

        var products = await _db.Products
            .Where(p => wanted.Keys.Contains(p.Id))
            .ToListAsync();

        if (products.Count != wanted.Count)
        {
            var missing = wanted.Keys.Except(products.Select(p => p.Id));
            return BadRequest($"Unknown product id(s): {string.Join(", ", missing)}.");
        }

        var currency = products.First().Currency;
        if (products.Any(p => p.Currency != currency))
            return BadRequest("All items in an order must share one currency.");

        var order = new Order
        {
            Currency = currency,
            TaxRateBps = req.TaxRateBps is >= 0 ? req.TaxRateBps.Value : 0,
            OrderNumber = await NextOrderNumberAsync()
        };

        foreach (var p in products)
        {
            var qty = wanted[p.Id];
            if (p.StockQty < qty)
                return Conflict($"Insufficient stock for '{p.Name}' (have {p.StockQty}, need {qty}).");

            order.Items.Add(new OrderItem
            {
                ProductId = p.Id,
                NameSnapshot = p.Name,
                UnitPriceMinor = p.PriceMinor,
                Quantity = qty,
                LineTotalMinor = p.PriceMinor * qty
            });
            p.StockQty -= qty;
        }

        order.SubtotalMinor = order.Items.Sum(i => i.LineTotalMinor);
        // Round half-up on the minor unit to avoid under-charging tax.
        order.TaxMinor = (order.SubtotalMinor * order.TaxRateBps + 5000) / 10000;
        order.TotalMinor = order.SubtotalMinor + order.TaxMinor;

        _db.Orders.Add(order);
        await _db.SaveChangesAsync();

        return CreatedAtAction(nameof(Get), new { id = order.Id }, OrderDto.From(order));
    }

    private async Task<string> NextOrderNumberAsync()
    {
        var today = DateTimeOffset.UtcNow;
        var prefix = $"ORD-{today:yyyyMMdd}-";
        var countToday = await _db.Orders.CountAsync(o => o.OrderNumber.StartsWith(prefix));
        return $"{prefix}{countToday + 1:D4}";
    }
}

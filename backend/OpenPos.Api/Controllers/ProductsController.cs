using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OpenPos.Api.Data;
using OpenPos.Api.Dtos;
using OpenPos.Api.Models;

namespace OpenPos.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ProductsController : ControllerBase
{
    private readonly PosDbContext _db;
    public ProductsController(PosDbContext db) => _db = db;

    /// <summary>List catalog products (active by default).</summary>
    [HttpGet]
    public async Task<ActionResult<IEnumerable<ProductDto>>> List([FromQuery] bool includeInactive = false)
    {
        var query = _db.Products.AsNoTracking().OrderBy(p => p.Name).AsQueryable();
        if (!includeInactive) query = query.Where(p => p.IsActive);
        var items = await query.ToListAsync();
        return Ok(items.Select(ProductDto.From));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ProductDto>> Get(Guid id)
    {
        var p = await _db.Products.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        return p is null ? NotFound() : Ok(ProductDto.From(p));
    }

    [HttpPost]
    public async Task<ActionResult<ProductDto>> Create(CreateProductRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Sku) || string.IsNullOrWhiteSpace(req.Name))
            return BadRequest("Sku and Name are required.");
        if (req.PriceMinor < 0)
            return BadRequest("PriceMinor must be >= 0.");
        if (await _db.Products.AnyAsync(p => p.Sku == req.Sku))
            return Conflict($"A product with SKU '{req.Sku}' already exists.");

        var p = new Product
        {
            Sku = req.Sku.Trim(),
            Name = req.Name.Trim(),
            Description = req.Description,
            PriceMinor = req.PriceMinor,
            Currency = string.IsNullOrWhiteSpace(req.Currency) ? "INR" : req.Currency,
            StockQty = req.StockQty
        };
        _db.Products.Add(p);
        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(Get), new { id = p.Id }, ProductDto.From(p));
    }
}

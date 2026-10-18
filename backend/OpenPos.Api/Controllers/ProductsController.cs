using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OpenPos.Api.Auth;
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
    [AdminAuthorize]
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

    /// <summary>Update a product. SKU may change but must stay unique.</summary>
    [HttpPut("{id:guid}")]
    [AdminAuthorize]
    public async Task<ActionResult<ProductDto>> Update(Guid id, UpdateProductRequest req)
    {
        var p = await _db.Products.FirstOrDefaultAsync(x => x.Id == id);
        if (p is null) return NotFound();

        if (string.IsNullOrWhiteSpace(req.Sku) || string.IsNullOrWhiteSpace(req.Name))
            return BadRequest("Sku and Name are required.");
        if (req.PriceMinor < 0)
            return BadRequest("PriceMinor must be >= 0.");
        if (req.StockQty < 0)
            return BadRequest("StockQty must be >= 0.");
        if (await _db.Products.AnyAsync(x => x.Sku == req.Sku && x.Id != id))
            return Conflict($"Another product already uses SKU '{req.Sku}'.");

        p.Sku = req.Sku.Trim();
        p.Name = req.Name.Trim();
        p.Description = req.Description;
        p.PriceMinor = req.PriceMinor;
        p.Currency = string.IsNullOrWhiteSpace(req.Currency) ? p.Currency : req.Currency;
        p.StockQty = req.StockQty;
        p.IsActive = req.IsActive;

        await _db.SaveChangesAsync();
        return Ok(ProductDto.From(p));
    }

    /// <summary>
    /// Delete a product. Past orders are unaffected: order lines keep their
    /// own name/price snapshot and reference the product only by id.
    /// </summary>
    [HttpDelete("{id:guid}")]
    [AdminAuthorize]
    public async Task<IActionResult> Delete(Guid id)
    {
        var p = await _db.Products.FirstOrDefaultAsync(x => x.Id == id);
        if (p is null) return NotFound();
        _db.Products.Remove(p);
        await _db.SaveChangesAsync();
        return NoContent();
    }
}

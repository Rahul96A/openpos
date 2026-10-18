using Microsoft.EntityFrameworkCore;
using OpenPos.Api.Models;

namespace OpenPos.Api.Data;

public class PosDbContext : DbContext
{
    public PosDbContext(DbContextOptions<PosDbContext> options) : base(options) { }

    public DbSet<Product> Products => Set<Product>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<Payment> Payments => Set<Payment>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Product>(e =>
        {
            e.HasIndex(p => p.Sku).IsUnique();
            e.Property(p => p.Sku).HasMaxLength(64);
            e.Property(p => p.Name).HasMaxLength(256);
        });

        b.Entity<Order>(e =>
        {
            e.HasIndex(o => o.OrderNumber).IsUnique();
            e.HasMany(o => o.Items)
             .WithOne(i => i.Order!)
             .HasForeignKey(i => i.OrderId)
             .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(o => o.Payment)
             .WithOne(p => p.Order!)
             .HasForeignKey<Payment>(p => p.OrderId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        // Seed a small demo catalog so the app is usable out of the box.
        b.Entity<Product>().HasData(
            new Product { Id = Guid.Parse("11111111-1111-1111-1111-111111111111"), Sku = "COF-001", Name = "Filter Coffee", Description = "Fresh South-Indian filter coffee", PriceMinor = 4000, Currency = "INR", StockQty = 500, CreatedAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero) },
            new Product { Id = Guid.Parse("22222222-2222-2222-2222-222222222222"), Sku = "TEA-001", Name = "Masala Chai", Description = "Spiced milk tea", PriceMinor = 3000, Currency = "INR", StockQty = 500, CreatedAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero) },
            new Product { Id = Guid.Parse("33333333-3333-3333-3333-333333333333"), Sku = "SND-001", Name = "Veg Sandwich", Description = "Grilled vegetable sandwich", PriceMinor = 12000, Currency = "INR", StockQty = 120, CreatedAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero) },
            new Product { Id = Guid.Parse("44444444-4444-4444-4444-444444444444"), Sku = "CKE-001", Name = "Chocolate Cake Slice", Description = "Rich dark chocolate cake", PriceMinor = 15000, Currency = "INR", StockQty = 60, CreatedAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero) },
            new Product { Id = Guid.Parse("55555555-5555-5555-5555-555555555555"), Sku = "WTR-001", Name = "Mineral Water 1L", Description = "Packaged drinking water", PriceMinor = 2000, Currency = "INR", StockQty = 1000, CreatedAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero) }
        );
    }
}

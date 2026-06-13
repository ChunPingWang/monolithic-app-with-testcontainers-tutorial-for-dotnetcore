using Inventory.Domain.Model;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Inventory.Infrastructure.Persistence;

public sealed class InventoryDbContext : DbContext
{
    public const string SchemaName = "inventory";

    public DbSet<Stock> Stocks => Set<Stock>();

    public InventoryDbContext(DbContextOptions<InventoryDbContext> options) : base(options) { }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        builder.HasDefaultSchema(SchemaName);
        builder.ApplyConfiguration(new StockConfiguration());
    }
}

internal sealed class StockConfiguration : IEntityTypeConfiguration<Stock>
{
    public void Configure(EntityTypeBuilder<Stock> b)
    {
        b.ToTable("stocks");
        b.HasKey(s => s.Id);
        b.Property(s => s.Id).HasConversion(id => id.Value, v => new StockId(v));
        b.Property(s => s.ProductId)
            .HasConversion(p => p.Value, v => new ProductRef(v))
            .HasColumnName("product_id");
        b.HasIndex(s => s.ProductId).IsUnique();
        b.Property(s => s.Available);
        b.Property(s => s.Reserved);
        b.Property(s => s.RowVersion).IsRowVersion();
        b.Ignore(s => s.DomainEvents);
        b.Ignore(s => s.Level);
        b.Ignore(s => s.TotalOnHand);
    }
}

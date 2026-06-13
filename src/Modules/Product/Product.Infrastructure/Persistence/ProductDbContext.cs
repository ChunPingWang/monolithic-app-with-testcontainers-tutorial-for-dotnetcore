using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Product.Domain.Model;
using Product.Infrastructure.Persistence.Configurations;

namespace Product.Infrastructure.Persistence;

public sealed class ProductDbContext : DbContext
{
    public const string SchemaName = "product";

    public DbSet<Order> Orders => Set<Order>();
    public DbSet<Domain.Model.Product> Products => Set<Domain.Model.Product>();
    public DbSet<OutboxMessage> Outbox => Set<OutboxMessage>();

    public ProductDbContext(DbContextOptions<ProductDbContext> options) : base(options) { }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        builder.HasDefaultSchema(SchemaName);
        builder.ApplyConfiguration(new OrderConfiguration());
        builder.ApplyConfiguration(new ProductConfiguration());
        builder.ApplyConfiguration(new OutboxMessageConfiguration());
    }
}

internal sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> b)
    {
        b.ToTable("outbox_messages");
        b.HasKey(o => o.Id);
        b.Property(o => o.EventType).IsRequired().HasMaxLength(256);
        b.Property(o => o.Payload).IsRequired();
        b.Property(o => o.CreatedAt);
        b.Property(o => o.ProcessedAt);
        b.Property(o => o.Attempts);
        b.Property(o => o.LastError).HasMaxLength(2000);
        b.HasIndex(o => o.ProcessedAt);
    }
}

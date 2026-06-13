using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Payment.Domain.Model;

namespace Payment.Infrastructure.Persistence;

public sealed class PaymentDbContext : DbContext
{
    public const string SchemaName = "payment";

    public DbSet<Domain.Model.Payment> Payments => Set<Domain.Model.Payment>();
    public DbSet<OutboxMessage> Outbox => Set<OutboxMessage>();

    public PaymentDbContext(DbContextOptions<PaymentDbContext> options) : base(options) { }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        builder.HasDefaultSchema(SchemaName);
        builder.ApplyConfiguration(new PaymentConfiguration());
        builder.ApplyConfiguration(new OutboxMessageConfiguration());
    }
}

internal sealed class PaymentConfiguration : IEntityTypeConfiguration<Domain.Model.Payment>
{
    public void Configure(EntityTypeBuilder<Domain.Model.Payment> b)
    {
        b.ToTable("payments");
        b.HasKey(p => p.Id);
        b.Property(p => p.Id).HasConversion(id => id.Value, v => new PaymentId(v));
        b.Property(p => p.OrderId)
            .HasConversion(id => id.Value, v => new OrderRef(v))
            .HasColumnName("order_id");
        b.Property(p => p.IdempotencyKey).IsRequired().HasMaxLength(128);
        b.HasIndex(p => p.IdempotencyKey).IsUnique();
        b.Property(p => p.StatusType).IsRequired().HasMaxLength(32);
        b.Property(p => p.StatusAt);
        b.Property(p => p.StatusReason).HasMaxLength(512);
        b.Property(p => p.ReceiptObjectKey).HasMaxLength(512);

        b.OwnsOne(p => p.Amount, money =>
        {
            money.Property(m => m.Amount).HasColumnName("amount_value").HasPrecision(18, 2);
            money.Property(m => m.Currency).HasColumnName("amount_currency").HasMaxLength(3);
        });

        b.Ignore(p => p.DomainEvents);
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

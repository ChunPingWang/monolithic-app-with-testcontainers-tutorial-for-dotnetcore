using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Product.Domain.Model;

namespace Product.Infrastructure.Persistence.Configurations;

public sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("orders");

        builder.HasKey(o => o.Id);
        builder.Property(o => o.Id)
            .HasConversion(id => id.Value, value => new OrderId(value));

        builder.Property(o => o.BuyerId)
            .HasConversion(id => id.Value, value => new BuyerId(value))
            .HasColumnName("buyer_id");

        builder.Property(o => o.StatusType).IsRequired().HasMaxLength(32);
        builder.Property(o => o.StatusAt);
        builder.Property(o => o.PaymentIdValue).HasColumnName("payment_id");
        builder.Property(o => o.StatusReason).HasMaxLength(512);

        builder.OwnsOne(o => o.TotalAmount, total =>
        {
            total.Property(m => m.Amount).HasColumnName("total_amount").HasPrecision(18, 2);
            total.Property(m => m.Currency).HasColumnName("total_currency").HasMaxLength(3);
        });

        builder.OwnsMany<OrderLine>("_lines", lines =>
        {
            lines.ToTable("order_lines");
            lines.WithOwner().HasForeignKey("OrderId");
            lines.Property<int>("LineNumber");
            lines.HasKey("OrderId", "LineNumber");

            lines.Property(l => l.ProductId)
                .HasConversion(pid => pid.Value, value => new ProductId(value));
            lines.Property(l => l.Quantity);

            lines.OwnsOne(l => l.UnitPrice, price =>
            {
                price.Property(m => m.Amount).HasColumnName("unit_price_amount").HasPrecision(18, 2);
                price.Property(m => m.Currency).HasColumnName("unit_price_currency").HasMaxLength(3);
            });
        });

        builder.Ignore(o => o.DomainEvents);
        builder.Navigation("_lines").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ShopSphere.Domain.Entities;

namespace ShopSphere.Infrastructure.Configurations;

public class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("Payments");

        builder.Property(p => p.Method).HasConversion<string>().HasMaxLength(30);
        builder.Property(p => p.Status).HasConversion<string>().HasMaxLength(30);
        builder.Property(p => p.Amount).HasPrecision(18, 2);
        builder.Property(p => p.GatewayOrderId).HasMaxLength(100);
        builder.Property(p => p.GatewayPaymentId).HasMaxLength(100);
        builder.Property(p => p.GatewayRefundId).HasMaxLength(100);
        builder.Property(p => p.FailureReason).HasMaxLength(500);

        // We search payments by the gateway order id when a webhook comes.
        builder.HasIndex(p => p.GatewayOrderId).IsUnique().HasFilter("[GatewayOrderId] IS NOT NULL");

        builder.HasOne(p => p.Order)
               .WithMany()
               .HasForeignKey(p => p.OrderId)
               .OnDelete(DeleteBehavior.Cascade);
    }
}

public class PaymentEventConfiguration : IEntityTypeConfiguration<PaymentEvent>
{
    public void Configure(EntityTypeBuilder<PaymentEvent> builder)
    {
        builder.ToTable("PaymentEvents");

        builder.Property(e => e.EventId).IsRequired().HasMaxLength(100);
        builder.Property(e => e.EventType).IsRequired().HasMaxLength(50);
        builder.Property(e => e.GatewayOrderId).HasMaxLength(100);

        // The same webhook event can be saved only once.
        builder.HasIndex(e => e.EventId).IsUnique();
    }
}

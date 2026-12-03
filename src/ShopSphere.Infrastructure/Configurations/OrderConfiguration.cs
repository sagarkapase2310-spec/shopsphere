using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ShopSphere.Domain.Entities;
using ShopSphere.Infrastructure.Identity;

namespace ShopSphere.Infrastructure.Configurations;

public class AddressConfiguration : IEntityTypeConfiguration<Address>
{
    public void Configure(EntityTypeBuilder<Address> builder)
    {
        builder.ToTable("Addresses");

        builder.Property(a => a.FullName).IsRequired().HasMaxLength(100);
        builder.Property(a => a.Phone).IsRequired().HasMaxLength(20);
        builder.Property(a => a.Line1).IsRequired().HasMaxLength(200);
        builder.Property(a => a.Line2).HasMaxLength(200);
        builder.Property(a => a.City).IsRequired().HasMaxLength(100);
        builder.Property(a => a.State).IsRequired().HasMaxLength(100);
        builder.Property(a => a.PostalCode).IsRequired().HasMaxLength(10);
        builder.Property(a => a.Country).IsRequired().HasMaxLength(100);

        builder.HasOne<ApplicationUser>()
               .WithMany()
               .HasForeignKey(a => a.UserId)
               .OnDelete(DeleteBehavior.Cascade);
    }
}

public class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("Orders");

        builder.Property(o => o.OrderNumber).IsRequired().HasMaxLength(30);
        builder.HasIndex(o => o.OrderNumber).IsUnique();

        // Save the status as text ("Pending") instead of a number (0). Easier to read in SQL.
        builder.Property(o => o.Status).HasConversion<string>().HasMaxLength(30);

        builder.Property(o => o.Subtotal).HasPrecision(18, 2);
        builder.Property(o => o.Discount).HasPrecision(18, 2);
        builder.Property(o => o.ShippingFee).HasPrecision(18, 2);
        builder.Property(o => o.Total).HasPrecision(18, 2);

        builder.Property(o => o.CustomerName).HasMaxLength(100);
        builder.Property(o => o.CustomerEmail).HasMaxLength(256);
        builder.Property(o => o.ShippingName).HasMaxLength(100);
        builder.Property(o => o.ShippingPhone).HasMaxLength(20);
        builder.Property(o => o.ShippingAddress).HasMaxLength(600);
        builder.Property(o => o.BillingName).HasMaxLength(100);
        builder.Property(o => o.BillingPhone).HasMaxLength(20);
        builder.Property(o => o.BillingAddress).HasMaxLength(600);

        // Same user + same idempotency key = only ONE order (the database makes sure).
        builder.Property(o => o.IdempotencyKey).HasMaxLength(100);
        builder.HasIndex(o => new { o.UserId, o.IdempotencyKey })
               .IsUnique()
               .HasFilter("[IdempotencyKey] IS NOT NULL");

        builder.HasIndex(o => o.UserId);

        // Phase 9: indexes for the dashboard and reports.
        // "IncludeProperties" = the index also stores these columns ("covering index"),
        // so SQL Server can answer SUM(Total) from the index only, without reading the big table.
        builder.HasIndex(o => new { o.Status, o.CreatedAt })
               .IncludeProperties(o => new { o.Total, o.Discount });

        builder.HasIndex(o => o.CreatedAt)
               .IncludeProperties(o => new { o.Status, o.Total });

        // Restrict: a user with orders cannot be deleted (we must keep order history).
        builder.HasOne<ApplicationUser>()
               .WithMany()
               .HasForeignKey(o => o.UserId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}

public class OrderItemConfiguration : IEntityTypeConfiguration<OrderItem>
{
    public void Configure(EntityTypeBuilder<OrderItem> builder)
    {
        builder.ToTable("OrderItems");

        builder.Property(i => i.ProductName).IsRequired().HasMaxLength(200);
        builder.Property(i => i.Sku).IsRequired().HasMaxLength(50);
        builder.Property(i => i.UnitPrice).HasPrecision(18, 2);
        builder.Property(i => i.LineTotal).HasPrecision(18, 2);

        builder.HasOne(i => i.Order)
               .WithMany(o => o.Items)
               .HasForeignKey(i => i.OrderId)
               .OnDelete(DeleteBehavior.Cascade);

        // Phase 9: the reports group order items by product. This index has everything they need.
        builder.HasIndex(i => i.OrderId)
               .IncludeProperties(i => new { i.ProductId, i.ProductName, i.Sku, i.Quantity, i.LineTotal });

        // Note: ProductId is only a number here (no foreign key),
        // because the order must stay even if the product changes or is deleted.
    }
}

public class OrderStatusHistoryConfiguration : IEntityTypeConfiguration<OrderStatusHistory>
{
    public void Configure(EntityTypeBuilder<OrderStatusHistory> builder)
    {
        builder.ToTable("OrderStatusHistory");

        builder.Property(h => h.Status).HasConversion<string>().HasMaxLength(30);
        builder.Property(h => h.Note).HasMaxLength(500);

        builder.HasOne(h => h.Order)
               .WithMany(o => o.StatusHistory)
               .HasForeignKey(h => h.OrderId)
               .OnDelete(DeleteBehavior.Cascade);
    }
}

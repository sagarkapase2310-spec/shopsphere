using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ShopSphere.Domain.Entities;

namespace ShopSphere.Infrastructure.Configurations;

public class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("Products");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.Name).IsRequired().HasMaxLength(200);
        builder.Property(p => p.Description).HasMaxLength(2000);
        builder.Property(p => p.Sku).IsRequired().HasMaxLength(50);

        // Money: 18 digits, 2 after the dot. Never use float/double for money.
        builder.Property(p => p.Price).HasPrecision(18, 2);

        // SQL Server "rowversion" column, used for optimistic concurrency.
        builder.Property(p => p.RowVersion).IsRowVersion();

        // SKU must be unique (the database also checks it).
        builder.HasIndex(p => p.Sku).IsUnique();

        // Indexes to make search / filter / sort faster.
        builder.HasIndex(p => p.Name);
        builder.HasIndex(p => p.Price);

        // Global query filter: EF adds "WHERE IsDeleted = 0" to every product query automatically.
        builder.HasQueryFilter(p => !p.IsDeleted);

        // Many products belong to one category.
        // Restrict = you cannot delete a category that still has products.
        builder.HasOne(p => p.Category)
               .WithMany(c => c.Products)
               .HasForeignKey(p => p.CategoryId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}

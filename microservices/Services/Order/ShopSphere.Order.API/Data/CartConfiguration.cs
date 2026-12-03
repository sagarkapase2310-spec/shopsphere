using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ShopSphere.Ordering;

public class CartConfiguration : IEntityTypeConfiguration<Cart>
{
    public void Configure(EntityTypeBuilder<Cart> builder)
    {
        builder.ToTable("Carts");

        // One cart per user.
        builder.HasIndex(c => c.UserId).IsUnique();

        builder.Property(c => c.CustomerEmail).HasMaxLength(256);
        builder.Property(c => c.CustomerName).HasMaxLength(200);

        // MICROSERVICES: no foreign key to the Users table any more.
        // Users live in the Identity database. We only keep the UserId number.
    }
}

public class CartItemConfiguration : IEntityTypeConfiguration<CartItem>
{
    public void Configure(EntityTypeBuilder<CartItem> builder)
    {
        builder.ToTable("CartItems");

        // The same product can be only once in a cart (we increase the quantity instead).
        builder.HasIndex(i => new { i.CartId, i.ProductId }).IsUnique();

        builder.HasOne(i => i.Cart)
               .WithMany(c => c.Items)
               .HasForeignKey(i => i.CartId)
               .OnDelete(DeleteBehavior.Cascade);

        // MICROSERVICES: no foreign key to Products. Products live in the Catalog database.
        // We keep only the ProductId and ask the Catalog service for name / price / stock.
    }
}

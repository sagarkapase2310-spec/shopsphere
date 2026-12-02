using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ShopSphere.Domain.Entities;
using ShopSphere.Infrastructure.Identity;

namespace ShopSphere.Infrastructure.Configurations;

// Table settings for the RefreshTokens table.
public class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.ToTable("RefreshTokens");

        builder.HasKey(t => t.Id);

        // SHA-256 hash as Base64 = 44 characters.
        builder.Property(t => t.TokenHash).IsRequired().HasMaxLength(100);
        builder.Property(t => t.ReplacedByTokenHash).HasMaxLength(100);

        // We search by hash on every refresh, so add a unique index.
        builder.HasIndex(t => t.TokenHash).IsUnique();

        // These are calculated in C#, not stored in the table.
        builder.Ignore(t => t.IsExpired);
        builder.Ignore(t => t.IsRevoked);
        builder.Ignore(t => t.IsActive);

        // Foreign key to Users. If a user is deleted, delete the tokens too.
        builder.HasOne<ApplicationUser>()
               .WithMany()
               .HasForeignKey(t => t.UserId)
               .OnDelete(DeleteBehavior.Cascade);
    }
}

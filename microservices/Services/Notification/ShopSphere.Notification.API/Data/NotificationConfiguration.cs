using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ShopSphere.Notifications;

public class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("Notifications");

        builder.Property(n => n.ToEmail).IsRequired().HasMaxLength(256);
        builder.Property(n => n.Type).HasConversion<string>().HasMaxLength(30);
        builder.Property(n => n.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(n => n.Subject).IsRequired().HasMaxLength(300);
        builder.Property(n => n.Body).IsRequired();
        builder.Property(n => n.LastError).HasMaxLength(1000);

        builder.HasIndex(n => n.Status);
        builder.HasIndex(n => n.UserId);

        // One email per event (old rows copied from the monolith have no EventId).
        builder.HasIndex(n => n.EventId).IsUnique().HasFilter("[EventId] IS NOT NULL");
    }
}

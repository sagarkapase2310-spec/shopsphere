using Microsoft.EntityFrameworkCore;

namespace ShopSphere.BuildingBlocks;

public static class MessagingSetup
{
    // Registers the RabbitMQ connection and the outbox worker for a service.
    // Usage in Program.cs: builder.Services.AddRabbitMqWithOutbox<OrderDbContext>(builder.Configuration);
    public static IServiceCollection AddRabbitMqWithOutbox<TDbContext>(this IServiceCollection services, IConfiguration configuration)
        where TDbContext : DbContext
    {
        services.Configure<RabbitMqSettings>(configuration.GetSection(RabbitMqSettings.SectionName));
        services.AddSingleton<RabbitMqConnection>();
        services.AddHostedService<OutboxPublisher<TDbContext>>();
        return services;
    }

    // Only the RabbitMQ connection (for a service that only LISTENS and never publishes, like Notification).
    public static IServiceCollection AddRabbitMq(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<RabbitMqSettings>(configuration.GetSection(RabbitMqSettings.SectionName));
        services.AddSingleton<RabbitMqConnection>();
        return services;
    }

    // Table settings for OutboxMessages and ProcessedMessages.
    // Call it from OnModelCreating of every DbContext: modelBuilder.AddMessagingTables();
    public static void AddMessagingTables(this ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<OutboxMessage>(entity =>
        {
            entity.ToTable("OutboxMessages");
            entity.HasKey(m => m.Id);
            entity.Property(m => m.RoutingKey).HasMaxLength(100).IsRequired();
            entity.Property(m => m.LastError).HasMaxLength(1000);

            // The publisher always looks for "not sent yet" rows.
            entity.HasIndex(m => new { m.SentAt, m.CreatedAt });
        });

        modelBuilder.Entity<ProcessedMessage>(entity =>
        {
            entity.ToTable("ProcessedMessages");
            entity.HasKey(m => m.MessageId);
            entity.Property(m => m.RoutingKey).HasMaxLength(100).IsRequired();
        });
    }
}

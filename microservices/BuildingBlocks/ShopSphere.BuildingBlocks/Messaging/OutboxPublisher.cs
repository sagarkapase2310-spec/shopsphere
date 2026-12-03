using System.Text;
using Microsoft.EntityFrameworkCore;
using RabbitMQ.Client;

namespace ShopSphere.BuildingBlocks;

// A background worker that runs all the time inside a service.
// Every 2 seconds: read the OutboxMessages rows that are not sent yet -> publish them to RabbitMQ -> mark them as sent.
//
// <TDbContext> = the database class of the service (OrderDbContext, CatalogDbContext...).
// We write this class only once and every service uses it with its own DbContext.
public class OutboxPublisher<TDbContext> : BackgroundService where TDbContext : DbContext
{
    private readonly IServiceProvider _serviceProvider;
    private readonly RabbitMqConnection _rabbitMq;
    private readonly ILogger<OutboxPublisher<TDbContext>> _logger;

    public OutboxPublisher(IServiceProvider serviceProvider, RabbitMqConnection rabbitMq, ILogger<OutboxPublisher<TDbContext>> logger)
    {
        _serviceProvider = serviceProvider;
        _rabbitMq = rabbitMq;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        IChannel? channel = null;

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // Open a channel the first time (or again if it was closed).
                if (channel == null || channel.IsClosed)
                {
                    var connection = await _rabbitMq.GetConnectionAsync(stoppingToken);

                    // "Publisher confirms" ON: BasicPublishAsync waits until RabbitMQ says "I have stored it".
                    // If RabbitMQ says no, it throws an error -> the row stays "not sent" and we try again later.
                    var options = new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true);
                    channel = await connection.CreateChannelAsync(options, stoppingToken);
                    await RabbitMqConnection.DeclareExchangeAsync(channel, stoppingToken);
                }

                await PublishPendingMessagesAsync(channel, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Outbox publisher error. Will try again.");
            }

            await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
        }
    }

    private async Task PublishPendingMessagesAsync(IChannel channel, CancellationToken stoppingToken)
    {
        // DbContext is "scoped" (one per request), so a background worker must create its own scope.
        using var scope = _serviceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<TDbContext>();

        var messages = await dbContext.Set<OutboxMessage>()
            .Where(m => m.SentAt == null)
            .OrderBy(m => m.CreatedAt)
            .Take(50)
            .ToListAsync(stoppingToken);

        foreach (var message in messages)
        {
            try
            {
                var properties = new BasicProperties
                {
                    MessageId = message.Id.ToString(),        // receivers use this to ignore duplicates
                    ContentType = "application/json",
                    DeliveryMode = DeliveryModes.Persistent,  // saved to disk, survives a RabbitMQ restart
                    Timestamp = new AmqpTimestamp(DateTimeOffset.UtcNow.ToUnixTimeSeconds()),
                    Headers = new Dictionary<string, object?>()
                };

                byte[] body = Encoding.UTF8.GetBytes(message.Payload);

                await channel.BasicPublishAsync(
                    exchange: RoutingKeys.ExchangeName,
                    routingKey: message.RoutingKey,
                    mandatory: false,
                    basicProperties: properties,
                    body: body,
                    cancellationToken: stoppingToken);

                message.SentAt = DateTime.UtcNow;
                message.Attempts++;
                _logger.LogInformation("Published {RoutingKey} (message {MessageId})", message.RoutingKey, message.Id);
            }
            catch (Exception ex)
            {
                message.Attempts++;
                message.LastError = ex.Message;
                _logger.LogWarning("Could not publish {RoutingKey}: {Error}", message.RoutingKey, ex.Message);

                // Save what we have and stop this round. The next round tries again.
                await dbContext.SaveChangesAsync(stoppingToken);
                throw;
            }

            // Save after every message, so a crash never sends the same message twice
            // (and if it does, the receivers ignore duplicates anyway).
            await dbContext.SaveChangesAsync(stoppingToken);
        }
    }
}

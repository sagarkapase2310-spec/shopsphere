using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace ShopSphere.BuildingBlocks;

// ONE connection to RabbitMQ for the whole service (a connection is expensive, a "channel" is cheap).
// Registered as a singleton. Every publisher/consumer opens its own channel on this connection.
public class RabbitMqConnection : IAsyncDisposable
{
    private readonly RabbitMqSettings _settings;
    private readonly ILogger<RabbitMqConnection> _logger;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private IConnection? _connection;

    public RabbitMqConnection(IOptions<RabbitMqSettings> settings, ILogger<RabbitMqConnection> logger)
    {
        _settings = settings.Value;
        _logger = logger;
    }

    // Returns the open connection. If RabbitMQ is not running yet, it tries again every 5 seconds.
    public async Task<IConnection> GetConnectionAsync(CancellationToken stoppingToken)
    {
        if (_connection != null && _connection.IsOpen)
        {
            return _connection;
        }

        // Only one thread may create the connection.
        await _lock.WaitAsync(stoppingToken);
        try
        {
            while (_connection == null || !_connection.IsOpen)
            {
                try
                {
                    var factory = new ConnectionFactory
                    {
                        HostName = _settings.HostName,
                        Port = _settings.Port,
                        UserName = _settings.UserName,
                        Password = _settings.Password,
                        // The connection name shows in the RabbitMQ dashboard (Connections tab).
                        ClientProvidedName = AppDomain.CurrentDomain.FriendlyName,
                        // If the network drops, the client reconnects by itself.
                        AutomaticRecoveryEnabled = true
                    };

                    _connection = await factory.CreateConnectionAsync(stoppingToken);
                    _logger.LogInformation("Connected to RabbitMQ at {Host}:{Port}", _settings.HostName, _settings.Port);
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    _logger.LogWarning("RabbitMQ is not reachable ({Error}). Trying again in 5 seconds...", ex.Message);
                    await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
                }
            }

            return _connection;
        }
        finally
        {
            _lock.Release();
        }
    }

    // Creates the exchange that all services use. Safe to call many times (RabbitMQ ignores it if it exists).
    public static async Task DeclareExchangeAsync(IChannel channel, CancellationToken stoppingToken)
    {
        await channel.ExchangeDeclareAsync(
            exchange: RoutingKeys.ExchangeName,
            type: ExchangeType.Topic,   // topic = route by routing key ("order.placed", "payment.*" ...)
            durable: true,              // survives a RabbitMQ restart
            autoDelete: false,
            cancellationToken: stoppingToken);
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection != null)
        {
            await _connection.CloseAsync();
            _connection.Dispose();
        }
    }
}

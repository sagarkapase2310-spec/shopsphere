using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace ShopSphere.BuildingBlocks;

// Base class for "a service that listens to RabbitMQ".
// A service makes a small class that inherits from this one and says:
//   - QueueName   : the name of its own queue, for example "catalog-service"
//   - RoutingKeys : which events it wants, for example "order.placed"
//   - HandleAsync : what to do with one message
//
// For every service this class creates 3 queues:
//
//   catalog-service         the normal queue (bound to the exchange with the routing keys)
//   catalog-service.retry   failed messages wait here 10 seconds, then RabbitMQ moves them back
//                           to the normal queue by itself (message TTL + dead-letter settings)
//   catalog-service.dead    messages that failed 4 times end here ("dead letter queue").
//                           Look at them in the RabbitMQ dashboard, fix the problem, move them back.
public abstract class RabbitMqConsumer : BackgroundService
{
    private const int MaxRetries = 3;
    private const int RetryDelayMilliseconds = 10000;

    // Our own headers (a header = extra information sent with the message).
    private const string AttemptHeader = "x-attempt";
    private const string RoutingKeyHeader = "x-original-routing-key";
    private const string ErrorHeader = "x-last-error";

    private readonly RabbitMqConnection _rabbitMq;
    private readonly IServiceProvider _serviceProvider;
    protected readonly ILogger Logger;

    private IChannel? _channel;

    protected RabbitMqConsumer(RabbitMqConnection rabbitMq, IServiceProvider serviceProvider, ILogger logger)
    {
        _rabbitMq = rabbitMq;
        _serviceProvider = serviceProvider;
        Logger = logger;
    }

    protected abstract string QueueName { get; }

    protected abstract string[] RoutingKeys { get; }

    // Do the work for ONE message.
    // Throw an exception if it failed -> the message is tried again later.
    // "services" is a fresh scope: get your DbContext and services from it.
    protected abstract Task HandleAsync(string routingKey, Guid messageId, string json, IServiceProvider services);

    // Helper for HandleAsync: JSON text -> event object
    protected static T Read<T>(string json)
    {
        return JsonSerializer.Deserialize<T>(json)
            ?? throw new Exception($"Could not read the message as {typeof(T).Name}.");
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var connection = await _rabbitMq.GetConnectionAsync(stoppingToken);
        _channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await RabbitMqConnection.DeclareExchangeAsync(_channel, stoppingToken);
        await DeclareQueuesAsync(_channel, stoppingToken);

        // Take max 10 messages at a time that are not "acked" yet.
        await _channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 10, global: false, cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(_channel);
        consumer.ReceivedAsync += OnMessageReceivedAsync;

        // autoAck: false = WE say "done" (ack) after the work is finished.
        // If the service crashes before the ack, RabbitMQ gives the message to us again.
        await _channel.BasicConsumeAsync(queue: QueueName, autoAck: false, consumer: consumer, cancellationToken: stoppingToken);

        Logger.LogInformation("Listening on queue '{Queue}' for: {Keys}", QueueName, string.Join(", ", RoutingKeys));

        // Keep this background worker alive until the service stops.
        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task DeclareQueuesAsync(IChannel channel, CancellationToken stoppingToken)
    {
        // 1. Dead letter queue (no special settings)
        await channel.QueueDeclareAsync(queue: QueueName + ".dead", durable: true, exclusive: false, autoDelete: false,
            arguments: null, cancellationToken: stoppingToken);

        // 2. Retry queue: nobody reads it. After 10 seconds (TTL) RabbitMQ "dead-letters" the message
        //    to the default exchange ("") with routing key = our main queue name -> back to the main queue.
        var retryArguments = new Dictionary<string, object?>
        {
            { "x-message-ttl", RetryDelayMilliseconds },
            { "x-dead-letter-exchange", "" },
            { "x-dead-letter-routing-key", QueueName }
        };
        await channel.QueueDeclareAsync(queue: QueueName + ".retry", durable: true, exclusive: false, autoDelete: false,
            arguments: retryArguments, cancellationToken: stoppingToken);

        // 3. Main queue + one binding per routing key
        await channel.QueueDeclareAsync(queue: QueueName, durable: true, exclusive: false, autoDelete: false,
            arguments: null, cancellationToken: stoppingToken);

        foreach (var routingKey in RoutingKeys)
        {
            await channel.QueueBindAsync(queue: QueueName, exchange: ShopSphere.Contracts.RoutingKeys.ExchangeName,
                routingKey: routingKey, arguments: null, cancellationToken: stoppingToken);
        }
    }

    private async Task OnMessageReceivedAsync(object sender, BasicDeliverEventArgs message)
    {
        string json = Encoding.UTF8.GetString(message.Body.ToArray());

        // After a retry the message comes back through the default exchange, so its routing key is the
        // queue name. The real event name is kept in our header.
        string routingKey = GetHeaderText(message, RoutingKeyHeader) ?? message.RoutingKey;
        int attempt = GetAttempt(message);

        Guid messageId = Guid.TryParse(message.BasicProperties.MessageId, out var id) ? id : Guid.NewGuid();

        try
        {
            using var scope = _serviceProvider.CreateScope();
            await HandleAsync(routingKey, messageId, json, scope.ServiceProvider);

            // Success -> remove the message from the queue.
            await _channel!.BasicAckAsync(message.DeliveryTag, multiple: false);
        }
        catch (Exception ex)
        {
            Logger.LogWarning("Message {RoutingKey} ({MessageId}) failed on try {Attempt}: {Error}",
                routingKey, messageId, attempt + 1, ex.Message);

            // Send a copy to the retry queue or (after 3 retries) to the dead letter queue...
            string targetQueue = attempt < MaxRetries ? QueueName + ".retry" : QueueName + ".dead";

            var properties = new BasicProperties
            {
                MessageId = messageId.ToString(),
                ContentType = "application/json",
                DeliveryMode = DeliveryModes.Persistent,
                Headers = new Dictionary<string, object?>
                {
                    { AttemptHeader, attempt + 1 },
                    { RoutingKeyHeader, routingKey },
                    { ErrorHeader, ex.Message.Length > 500 ? ex.Message.Substring(0, 500) : ex.Message }
                }
            };

            // exchange "" = the default exchange: it sends the message straight to the queue with that name.
            await _channel!.BasicPublishAsync(exchange: "", routingKey: targetQueue, mandatory: false,
                basicProperties: properties, body: message.Body);

            // ...and remove the original.
            await _channel.BasicAckAsync(message.DeliveryTag, multiple: false);

            if (targetQueue.EndsWith(".dead"))
            {
                Logger.LogError("Message {RoutingKey} ({MessageId}) moved to the DEAD LETTER queue '{Queue}'.",
                    routingKey, messageId, targetQueue);
            }
        }
    }

    private static int GetAttempt(BasicDeliverEventArgs message)
    {
        var headers = message.BasicProperties.Headers;
        if (headers != null && headers.TryGetValue(AttemptHeader, out var value) && value is int number)
        {
            return number;
        }

        return 0;
    }

    private static string? GetHeaderText(BasicDeliverEventArgs message, string name)
    {
        var headers = message.BasicProperties.Headers;
        if (headers != null && headers.TryGetValue(name, out var value) && value is byte[] bytes)
        {
            // Text headers arrive as bytes.
            return Encoding.UTF8.GetString(bytes);
        }

        return null;
    }

    public override void Dispose()
    {
        _channel?.Dispose();
        base.Dispose();
    }
}

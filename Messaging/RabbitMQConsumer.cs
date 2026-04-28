using System.Text;
using System.Text.Json;
using OrderServiceAPI.Repositories;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace OrderServiceAPI.Messaging;

/// <summary>
/// Background service that subscribes to the gc.events exchange and
/// handles user-deleted events by nullifying the UserId on affected orders.
/// </summary>
public class RabbitMQConsumer : BackgroundService
{
    private const string ExchangeName = "gc.events";
    private const string QueueName = "order.user-events";
    private const string RoutingKey = "user.deleted";

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<RabbitMQConsumer> _logger;
    private readonly string _hostName;

    public RabbitMQConsumer(
        IServiceScopeFactory scopeFactory,
        ILogger<RabbitMQConsumer> logger,
        IConfiguration configuration)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _hostName = Environment.GetEnvironmentVariable("RABBITMQ_HOST")
                    ?? configuration["RABBITMQ_HOST"]
                    ?? "localhost";
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ConsumeAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "RabbitMQ consumer disconnected — retrying in 5 s");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }

    private async Task ConsumeAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory { HostName = _hostName };
        await using var connection = await factory.CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await channel.ExchangeDeclareAsync(
            exchange: ExchangeName,
            type: ExchangeType.Topic,
            durable: true,
            autoDelete: false,
            cancellationToken: stoppingToken);

        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            cancellationToken: stoppingToken);

        await channel.QueueBindAsync(
            queue: QueueName,
            exchange: ExchangeName,
            routingKey: RoutingKey,
            cancellationToken: stoppingToken);

        _logger.LogInformation("RabbitMQ consumer ready on queue {Queue}", QueueName);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            try
            {
                var json = Encoding.UTF8.GetString(ea.Body.ToArray());
                var payload = JsonSerializer.Deserialize<UserDeletedPayload>(json);
                if (payload is null) return;

                _logger.LogInformation("Received user-deleted event for {UserId}", payload.UserId);

                using var scope = _scopeFactory.CreateScope();
                var repo = scope.ServiceProvider.GetRequiredService<IOrderRepository>();
                await repo.NullifyUserAsync(payload.UserId);

                _logger.LogInformation("Nullified UserId {UserId} on affected orders", payload.UserId);
                await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing user-deleted event");
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true);
            }
        };

        await channel.BasicConsumeAsync(queue: QueueName, autoAck: false, consumer: consumer,
            cancellationToken: stoppingToken);

        await Task.Delay(Timeout.Infinite, stoppingToken);
    }

    private record UserDeletedPayload(Guid UserId);
}

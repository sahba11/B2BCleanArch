using System.Text;
using System.Text.Json;
using B2B.Domain.Events;
using B2B.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace B2B.Infrastructure.BackgroundJobs;

public sealed class CardOrderCreatedConsumerJob : BackgroundService
{
    private const string ExchangeName = "b2b.events";
    private const string QueueName = "b2b.card-orders.created";
    private const string RoutingKey = nameof(CardOrderCreatedEvent);

    private const string DeadLetterExchangeName = "b2b.events.dlx";
    private const string DeadLetterQueueName = "b2b.card-orders.created.dlq";
    private const int MaxRetryAttempts = 3;

    private readonly ILogger<CardOrderCreatedConsumerJob> _logger;
    private readonly IConfiguration _configuration;
    private readonly IServiceScopeFactory _scopeFactory;
    private IConnection? _connection;
    private IChannel? _channel;

    public CardOrderCreatedConsumerJob(
        ILogger<CardOrderCreatedConsumerJob> logger,
        IConfiguration configuration,
        IServiceScopeFactory scopeFactory)
    {
        _logger = logger;
        _configuration = configuration;
        _scopeFactory = scopeFactory;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var rabbitSection = _configuration.GetSection("RabbitMq");
        var factory = new ConnectionFactory
        {
            HostName = rabbitSection["HostName"] ?? _configuration["RabbitMQ:HostName"] ?? "localhost",
            Port = rabbitSection.GetValue("Port", 5672),
            UserName = rabbitSection["UserName"] ?? "guest",
            Password = rabbitSection["Password"] ?? "guest"
        };

        _connection = await factory.CreateConnectionAsync(stoppingToken);
        _channel = await _connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await _channel.ExchangeDeclareAsync(
            exchange: DeadLetterExchangeName,
            type: ExchangeType.Topic,
            durable: true,
            autoDelete: false,
            cancellationToken: stoppingToken);

        await _channel.QueueDeclareAsync(
            queue: DeadLetterQueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            cancellationToken: stoppingToken);

        await _channel.QueueBindAsync(
            queue: DeadLetterQueueName,
            exchange: DeadLetterExchangeName,
            routingKey: RoutingKey,
            cancellationToken: stoppingToken);

        await _channel.ExchangeDeclareAsync(
            exchange: ExchangeName,
            type: ExchangeType.Topic,
            durable: true,
            autoDelete: false,
            cancellationToken: stoppingToken);

        var queueArgs = new Dictionary<string, object?>
        {
            ["x-dead-letter-exchange"] = DeadLetterExchangeName,
            ["x-dead-letter-routing-key"] = RoutingKey
        };

        await _channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: queueArgs,
            cancellationToken: stoppingToken);

        await _channel.QueueBindAsync(
            queue: QueueName,
            exchange: ExchangeName,
            routingKey: RoutingKey,
            cancellationToken: stoppingToken);

        await _channel.BasicQosAsync(
            prefetchSize: 0,
            prefetchCount: 1,
            global: false,
            cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(_channel);

        consumer.ReceivedAsync += async (_, eventArgs) =>
        {
            var correlationId = eventArgs.BasicProperties?.CorrelationId
                                ?? eventArgs.BasicProperties?.MessageId
                                ?? "N/A";

            try
            {
                var json = Encoding.UTF8.GetString(eventArgs.Body.Span);
                var cardOrderEvent = JsonSerializer.Deserialize<CardOrderCreatedEvent>(json);

                if (cardOrderEvent is null)
                {
                    _logger.LogWarning(
                        "Received null CardOrderCreatedEvent payload. Sending to DLQ. DeliveryTag: {DeliveryTag}, CorrelationId: {CorrelationId}",
                        eventArgs.DeliveryTag,
                        correlationId);

                    await _channel.BasicNackAsync(
                        deliveryTag: eventArgs.DeliveryTag,
                        multiple: false,
                        requeue: false,
                        cancellationToken: stoppingToken);
                    return;
                }

                using var scope = _scopeFactory.CreateScope();
                var dbContext = scope.ServiceProvider.GetRequiredService<B2BDbContext>();

                var alreadyProcessed = await dbContext.ProcessedCardOrderEvents
                    .AnyAsync(x => x.CardOrderId == cardOrderEvent.CardOrderId, stoppingToken);

                if (alreadyProcessed)
                {
                    _logger.LogInformation(
                        "Duplicate CardOrderCreatedEvent skipped. CardOrderId: {CardOrderId}, CorrelationId: {CorrelationId}",
                        cardOrderEvent.CardOrderId,
                        correlationId);

                    await _channel.BasicAckAsync(
                        deliveryTag: eventArgs.DeliveryTag,
                        multiple: false,
                        cancellationToken: stoppingToken);
                    return;
                }

                var cardOrder = await dbContext.CardOrders
                    .FirstOrDefaultAsync(o => o.Id == cardOrderEvent.CardOrderId, stoppingToken);

                if (cardOrder is null)
                {
                    _logger.LogWarning(
                        "CardOrder {CardOrderId} not found. Sending to DLQ. DeliveryTag: {DeliveryTag}, CorrelationId: {CorrelationId}",
                        cardOrderEvent.CardOrderId,
                        eventArgs.DeliveryTag,
                        correlationId);

                    await _channel.BasicNackAsync(
                        deliveryTag: eventArgs.DeliveryTag,
                        multiple: false,
                        requeue: false,
                        cancellationToken: stoppingToken);
                    return;
                }

                cardOrder.MarkIssued(DateTime.UtcNow);

                _logger.LogInformation(
                    "Issued {CardCount} cards for CardOrderId: {CardOrderId}, Company: {CompanyName}, LimitPerCard: {CreditLimitPerCard}, CorrelationId: {CorrelationId}",
                    cardOrder.CardCount,
                    cardOrder.Id,
                    cardOrder.CompanyName,
                    cardOrder.CreditLimitPerCard,
                    correlationId);

                dbContext.ProcessedCardOrderEvents.Add(new ProcessedCardOrderEvent
                {
                    CardOrderId = cardOrderEvent.CardOrderId,
                    CorrelationId = correlationId,
                    ProcessedOnUtc = DateTime.UtcNow
                });

                await dbContext.SaveChangesAsync(stoppingToken);

                await _channel.BasicAckAsync(
                    deliveryTag: eventArgs.DeliveryTag,
                    multiple: false,
                    cancellationToken: stoppingToken);
            }
            catch (JsonException ex)
            {
                _logger.LogError(
                    ex,
                    "Failed to deserialize CardOrderCreatedEvent. Sending to DLQ. DeliveryTag: {DeliveryTag}, CorrelationId: {CorrelationId}",
                    eventArgs.DeliveryTag,
                    correlationId);

                await _channel.BasicNackAsync(
                    deliveryTag: eventArgs.DeliveryTag,
                    multiple: false,
                    requeue: false,
                    cancellationToken: stoppingToken);
            }
            catch (Exception ex)
            {
                var retryCount = GetRetryCount(eventArgs.BasicProperties?.Headers);
                var shouldRequeue = retryCount < MaxRetryAttempts;

                _logger.LogError(
                    ex,
                    "Error processing CardOrderCreatedEvent (Retry {RetryCount}/{MaxRetries}). Requeue: {Requeue}, DeliveryTag: {DeliveryTag}, CorrelationId: {CorrelationId}",
                    retryCount,
                    MaxRetryAttempts,
                    shouldRequeue,
                    eventArgs.DeliveryTag,
                    correlationId);

                await _channel.BasicNackAsync(
                    deliveryTag: eventArgs.DeliveryTag,
                    multiple: false,
                    requeue: shouldRequeue,
                    cancellationToken: stoppingToken);
            }
        };

        await _channel.BasicConsumeAsync(
            queue: QueueName,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        await Task.Delay(Timeout.Infinite, stoppingToken);
    }

    private static int GetRetryCount(IDictionary<string, object?>? headers)
    {
        if (headers is null || !headers.TryGetValue("x-death", out var rawDeath) || rawDeath is not IList<object> deathList)
        {
            return 0;
        }

        var totalCount = 0;
        foreach (var entry in deathList)
        {
            if (entry is IDictionary<string, object?> deathEntry &&
                deathEntry.TryGetValue("count", out var countObj))
            {
                totalCount += Convert.ToInt32(countObj);
            }
        }

        return totalCount;
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_channel is not null)
        {
            await _channel.CloseAsync(cancellationToken);
            await _channel.DisposeAsync();
        }

        if (_connection is not null)
        {
            await _connection.CloseAsync(cancellationToken);
            await _connection.DisposeAsync();
        }

        await base.StopAsync(cancellationToken);
    }
}
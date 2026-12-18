using System.Text;
using System.Text.Json;
using B2B.Application.Abstractions;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;

namespace B2B.Infrastructure.Messaging;

public sealed class RabbitMqEventPublisher : IEventPublisher
{
    private const string ExchangeName = "b2b.events";
    private readonly IConnection _connection;
    private readonly ILogger<RabbitMqEventPublisher> _logger;

    public RabbitMqEventPublisher(
        IConnection connection,
        ILogger<RabbitMqEventPublisher> logger)
    {
        _connection = connection;
        _logger = logger;
    }

    public Task PublishAsync<TEvent>(TEvent @event, CancellationToken cancellationToken = default)
        where TEvent : class
    {
        ArgumentNullException.ThrowIfNull(@event);
        return PublishCoreAsync(@event, correlationId: null, cancellationToken);
    }

    public Task PublishAsync(object domainEvent, string? correlationId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        return PublishCoreAsync(domainEvent, correlationId, cancellationToken);
    }

    private async Task PublishCoreAsync(object domainEvent, string? correlationId, CancellationToken cancellationToken)
    {
        var eventType = domainEvent.GetType();
        var routingKey = eventType.Name;
        var messageId = string.IsNullOrWhiteSpace(correlationId) ? Guid.NewGuid().ToString() : correlationId;

        try
        {
            await using var channel = await _connection.CreateChannelAsync(cancellationToken: cancellationToken);

            await channel.ExchangeDeclareAsync(
                exchange: ExchangeName,
                type: ExchangeType.Topic,
                durable: true,
                autoDelete: false,
                cancellationToken: cancellationToken);

            var json = JsonSerializer.Serialize(domainEvent, eventType);
            var body = Encoding.UTF8.GetBytes(json);

            var props = new BasicProperties
            {
                MessageId = messageId,
                CorrelationId = correlationId,
                Persistent = true,
                ContentType = "application/json",
                Type = eventType.FullName ?? eventType.Name,
                Timestamp = new AmqpTimestamp(DateTimeOffset.UtcNow.ToUnixTimeSeconds())
            };

            await channel.BasicPublishAsync(
                exchange: ExchangeName,
                routingKey: routingKey,
                mandatory: false,
                basicProperties: props,
                body: body,
                cancellationToken: cancellationToken);

            _logger.LogInformation(
                "Published event {EventType} to exchange {Exchange} with routing key {RoutingKey}. MessageId={MessageId}, CorrelationId={CorrelationId}",
                eventType.Name,
                ExchangeName,
                routingKey,
                messageId,
                correlationId);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to publish event {EventType} to exchange {Exchange} with routing key {RoutingKey}. MessageId={MessageId}, CorrelationId={CorrelationId}",
                eventType.Name,
                ExchangeName,
                routingKey,
                messageId,
                correlationId);
            throw;
        }
    }
}
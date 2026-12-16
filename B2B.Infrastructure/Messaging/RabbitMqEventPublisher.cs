using System.Text;
using System.Text.Json;
using B2B.Application.Abstractions;
using RabbitMQ.Client;

namespace B2B.Infrastructure.Messaging;

public sealed class RabbitMqEventPublisher : IEventPublisher
{
    private const string ExchangeName = "b2b.events";
    private readonly IConnection _connection;

    public RabbitMqEventPublisher(IConnection connection)
    {
        _connection = connection;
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
        await using var channel = await _connection.CreateChannelAsync(cancellationToken: cancellationToken);

        await channel.ExchangeDeclareAsync(
            exchange: ExchangeName,
            type: ExchangeType.Topic,
            durable: true,
            autoDelete: false,
            cancellationToken: cancellationToken);

        var eventType = domainEvent.GetType();
        var routingKey = eventType.Name;
        var json = JsonSerializer.Serialize(domainEvent, eventType);
        var body = Encoding.UTF8.GetBytes(json);

        var props = new BasicProperties
        {
            MessageId = string.IsNullOrWhiteSpace(correlationId) ? Guid.NewGuid().ToString() : correlationId,
            CorrelationId = correlationId,
            Persistent = true,
            ContentType = "application/json"
        };

        await channel.BasicPublishAsync(
            exchange: ExchangeName,
            routingKey: routingKey,
            mandatory: false,
            basicProperties: props,
            body: body,
            cancellationToken: cancellationToken);
    }
}
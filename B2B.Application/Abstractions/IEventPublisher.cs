namespace B2B.Application.Abstractions;

public interface IEventPublisher
{
    Task PublishAsync<TEvent>(TEvent @event, CancellationToken cancellationToken = default)
        where TEvent : class;

    Task PublishAsync(object domainEvent, string? correlationId, CancellationToken cancellationToken = default);
}
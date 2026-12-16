using B2B.Domain.Events;

namespace B2B.Application.Abstractions;

public interface IOutboxWriter
{
    Task AddDomainEventsAsync(
        IEnumerable<IDomainEvent> domainEvents,
        string correlationId,
        CancellationToken cancellationToken = default);
}
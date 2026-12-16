using System.Text.Json;
using B2B.Application.Abstractions;
using B2B.Domain.Events;

namespace B2B.Infrastructure.Persistence.Repositories;

public sealed class OutboxWriter : IOutboxWriter
{
    private readonly B2BDbContext _dbContext;

    public OutboxWriter(B2BDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task AddDomainEventsAsync(
        IEnumerable<IDomainEvent> domainEvents,
        string correlationId,
        CancellationToken cancellationToken = default)
    {
        var messages = domainEvents.Select(domainEvent =>
        {
            var eventType = domainEvent.GetType();
            return new OutboxMessage
            {
                Id = Guid.NewGuid(),
                Type = eventType.AssemblyQualifiedName!,
                Content = JsonSerializer.Serialize(domainEvent, eventType),
                OccurredOnUtc = domainEvent.OccurredOnUtc,
                CorrelationId = correlationId
            };
        });

        return _dbContext.OutboxMessages.AddRangeAsync(messages, cancellationToken);
    }
}
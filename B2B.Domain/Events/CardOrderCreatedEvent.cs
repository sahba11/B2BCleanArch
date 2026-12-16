namespace B2B.Domain.Events;

public sealed record CardOrderCreatedEvent(
    Guid CardOrderId,
    string CompanyName,
    int CardCount,
    decimal CreditLimitPerCard,
    DateTime OccurredOnUtc) : IDomainEvent;
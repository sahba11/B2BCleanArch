using B2B.Domain.Events;

namespace B2B.Domain.Entities;

public sealed class CardOrder
{
    private readonly List<IDomainEvent> _domainEvents = new();

    private CardOrder() { }

    private CardOrder(
        Guid id,
        string companyName,
        int cardCount,
        decimal creditLimitPerCard,
        DateTime createdAtUtc)
    {
        Id = id;
        CompanyName = companyName;
        CardCount = cardCount;
        CreditLimitPerCard = creditLimitPerCard;
        CreatedAtUtc = createdAtUtc;
        Status = "PendingIssuance";
    }

    public Guid Id { get; private set; }
    public string CompanyName { get; private set; } = string.Empty;
    public int CardCount { get; private set; }
    public decimal CreditLimitPerCard { get; private set; }
    public decimal TotalRequestedCreditLimit => CardCount * CreditLimitPerCard;
    public string Status { get; private set; } = "PendingIssuance";
    public DateTime CreatedAtUtc { get; private set; }

    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    public static CardOrder Create(string companyName, int cardCount, decimal creditLimitPerCard)
    {
        if (string.IsNullOrWhiteSpace(companyName))
            throw new ArgumentException("Company name is required.", nameof(companyName));

        if (cardCount <= 0)
            throw new ArgumentOutOfRangeException(nameof(cardCount), "Card count must be greater than zero.");

        if (creditLimitPerCard <= 0)
            throw new ArgumentOutOfRangeException(nameof(creditLimitPerCard), "Credit limit must be greater than zero.");

        var now = DateTime.UtcNow;
        var order = new CardOrder(
            Guid.NewGuid(),
            companyName.Trim(),
            cardCount,
            creditLimitPerCard,
            now);

        order._domainEvents.Add(new CardOrderCreatedEvent(
            order.Id,
            order.CompanyName,
            order.CardCount,
            order.CreditLimitPerCard,
            now));

        return order;
    }

    public void ClearDomainEvents() => _domainEvents.Clear();

    public DateTime? IssuedAtUtc { get; private set; }

    public void MarkIssued(DateTime issuedAtUtc)
    {
        if (Status == "Issued")
            return;

        Status = "Issued";
        IssuedAtUtc = issuedAtUtc;
    }

}
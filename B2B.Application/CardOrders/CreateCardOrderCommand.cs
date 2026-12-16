using B2B.Application.Abstractions;
using B2B.Domain.Entities;

namespace B2B.Application.CardOrders;

public sealed record CreateCardOrderCommand(
    string CompanyName,
    int CardCount,
    decimal CreditLimitPerCard);

public sealed record CreateCardOrderResult(
    Guid Id,
    string CompanyName,
    int CardCount,
    decimal CreditLimitPerCard,
    decimal TotalRequestedCreditLimit,
    string Status,
    DateTime CreatedAtUtc);

public sealed class CreateCardOrderHandler
{
    private readonly ICardOrderRepository _cardOrderRepository;
    private readonly IOutboxWriter _outboxWriter;
    private readonly IUnitOfWork _unitOfWork;

    public CreateCardOrderHandler(
        ICardOrderRepository cardOrderRepository,
        IOutboxWriter outboxWriter,
        IUnitOfWork unitOfWork)
    {
        _cardOrderRepository = cardOrderRepository;
        _outboxWriter = outboxWriter;
        _unitOfWork = unitOfWork;
    }

    public async Task<CreateCardOrderResult> HandleAsync(
        CreateCardOrderCommand command,
        CancellationToken cancellationToken = default)
    {
        var cardOrder = CardOrder.Create(
            command.CompanyName,
            command.CardCount,
            command.CreditLimitPerCard);

        var correlationId = cardOrder.Id.ToString();

        await _cardOrderRepository.AddAsync(cardOrder, cancellationToken);
        await _outboxWriter.AddDomainEventsAsync(cardOrder.DomainEvents, correlationId, cancellationToken);

        cardOrder.ClearDomainEvents();
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return new CreateCardOrderResult(
            cardOrder.Id,
            cardOrder.CompanyName,
            cardOrder.CardCount,
            cardOrder.CreditLimitPerCard,
            cardOrder.TotalRequestedCreditLimit,
            cardOrder.Status,
            cardOrder.CreatedAtUtc);
    }
}
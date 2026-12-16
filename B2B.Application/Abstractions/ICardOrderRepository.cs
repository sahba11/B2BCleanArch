using B2B.Domain.Entities;

namespace B2B.Application.Abstractions;

public interface ICardOrderRepository
{

    Task AddAsync(CardOrder cardOrder, CancellationToken cancellationToken = default);


    Task<CardOrder?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
}
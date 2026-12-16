using B2B.Application.Abstractions;
using B2B.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace B2B.Infrastructure.Persistence.Repositories;

public sealed class CardOrderRepository : ICardOrderRepository
{
    private readonly B2BDbContext _dbContext;

    public CardOrderRepository(B2BDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task AddAsync(CardOrder cardOrder, CancellationToken cancellationToken = default)
    {
        return _dbContext.CardOrders.AddAsync(cardOrder, cancellationToken).AsTask();
    }


    public async Task<CardOrder?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _dbContext.CardOrders
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
    }
}
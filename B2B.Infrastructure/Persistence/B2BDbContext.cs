using B2B.Application.Abstractions;
using B2B.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace B2B.Infrastructure.Persistence;

public sealed class B2BDbContext : DbContext, IUnitOfWork
{
    public B2BDbContext(DbContextOptions<B2BDbContext> options) : base(options)
    {
    }

    public DbSet<CardOrder> CardOrders => Set<CardOrder>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<ProcessedCardOrderEvent> ProcessedCardOrderEvents => Set<ProcessedCardOrderEvent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(B2BDbContext).Assembly);
    }
}
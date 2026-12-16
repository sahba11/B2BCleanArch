using B2B.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace B2B.Infrastructure.Persistence.Configurations;

public sealed class CardOrderConfiguration : IEntityTypeConfiguration<CardOrder>
{
    public void Configure(EntityTypeBuilder<CardOrder> builder)
    {
        builder.ToTable("CardOrders");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.CompanyName)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(x => x.CardCount)
            .IsRequired();

        builder.Property(x => x.CreditLimitPerCard)
            .HasColumnType("decimal(18,2)")
            .IsRequired();

        builder.Ignore(x => x.TotalRequestedCreditLimit);
        builder.Ignore(x => x.DomainEvents);

        builder.Property(x => x.Status)
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(x => x.CreatedAtUtc)
            .IsRequired();
    }
}
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace B2B.Infrastructure.Persistence.Configurations;

public sealed class ProcessedCardOrderEventConfiguration : IEntityTypeConfiguration<ProcessedCardOrderEvent>
{
    public void Configure(EntityTypeBuilder<ProcessedCardOrderEvent> builder)
    {
        builder.ToTable("ProcessedCardOrderEvents");
        builder.HasKey(x => x.CardOrderId);

        builder.Property(x => x.CorrelationId)
            .HasMaxLength(100);

        builder.Property(x => x.ProcessedOnUtc)
            .IsRequired();
    }
}
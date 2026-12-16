namespace B2B.Infrastructure.Persistence;

public sealed class ProcessedCardOrderEvent
{
    public Guid CardOrderId { get; set; }
    public string? CorrelationId { get; set; }
    public DateTime ProcessedOnUtc { get; set; }
}
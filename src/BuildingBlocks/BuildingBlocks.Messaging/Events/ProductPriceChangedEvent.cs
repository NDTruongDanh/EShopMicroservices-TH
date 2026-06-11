namespace BuildingBlocks.Messaging.Events;
public record ProductPriceChangedEvent : IntegrationEvent
{
    public Guid ProductId { get; set; } = default!;
    public string ProductName { get; set; } = default!;
    public decimal NewPrice { get; set; } = default!;
}

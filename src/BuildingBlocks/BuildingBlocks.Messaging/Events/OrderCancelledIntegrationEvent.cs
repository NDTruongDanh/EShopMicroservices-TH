namespace BuildingBlocks.Messaging.Events;

public record OrderCancelledIntegrationEvent : IntegrationEvent
{
    public Guid OrderId { get; init; }
    public Guid CustomerId { get; init; }
    public string OrderName { get; init; } = default!;
    public string PreviousStatus { get; init; } = default!;
    public string CurrentStatus { get; init; } = default!;
    public string Reason { get; init; } = default!;
}

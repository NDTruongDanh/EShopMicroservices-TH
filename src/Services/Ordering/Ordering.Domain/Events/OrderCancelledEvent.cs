namespace Ordering.Domain.Events;

public record OrderCancelledEvent(Order order, OrderStatus PreviousStatus, string Reason) : IDomainEvent;

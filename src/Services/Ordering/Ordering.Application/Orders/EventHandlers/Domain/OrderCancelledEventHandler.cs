using BuildingBlocks.Messaging.Events;
using MassTransit;

namespace Ordering.Application.Orders.EventHandlers.Domain;

public class OrderCancelledEventHandler
    (IPublishEndpoint publishEndpoint, ILogger<OrderCancelledEventHandler> logger)
    : INotificationHandler<OrderCancelledEvent>
{
    public async Task Handle(OrderCancelledEvent domainEvent, CancellationToken cancellationToken)
    {
        logger.LogInformation("Domain Event handled: {DomainEvent}", domainEvent.GetType().Name);

        var integrationEvent = new OrderCancelledIntegrationEvent
        {
            OrderId = domainEvent.order.Id.Value,
            CustomerId = domainEvent.order.CustomerId.Value,
            OrderName = domainEvent.order.OrderName.Value,
            PreviousStatus = domainEvent.PreviousStatus.ToString(),
            CurrentStatus = domainEvent.order.Status.ToString(),
            Reason = domainEvent.Reason
        };

        await publishEndpoint.Publish(integrationEvent, cancellationToken);
    }
}

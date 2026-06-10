using BuildingBlocks.Exceptions;
using Ordering.Domain.Exceptions;

namespace Ordering.Application.Orders.Commands.CancelOrder;

public class CancelOrderHandler(IApplicationDbContext dbContext)
    : ICommandHandler<CancelOrderCommand, CancelOrderResult>
{
    public async Task<CancelOrderResult> Handle(CancelOrderCommand command, CancellationToken cancellationToken)
    {
        var orderId = OrderId.Of(command.OrderId);
        var order = await dbContext.Orders
            .FindAsync([orderId], cancellationToken: cancellationToken);

        if (order is null)
        {
            throw new OrderNotFoundException(command.OrderId);
        }

        try
        {
            order.Cancel(command.Reason);
        }
        catch (DomainException exception)
        {
            throw new BadRequestException(exception.Message);
        }

        dbContext.Orders.Update(order);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new CancelOrderResult(true);
    }
}

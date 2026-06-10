using Ordering.Application.Orders.Commands.CancelOrder;

namespace Ordering.API.Endpoints;

public record CancelOrderRequest(string Reason);
public record CancelOrderResponse(bool IsSuccess);

public class CancelOrder : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("/orders/{id:guid}/cancel", async (Guid id, CancelOrderRequest request, ISender sender) =>
        {
            var result = await sender.Send(new CancelOrderCommand(id, request.Reason));

            var response = result.Adapt<CancelOrderResponse>();

            return Results.Ok(response);
        })
        .WithName("CancelOrder")
        .Produces<CancelOrderResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .WithSummary("Cancel Order")
        .WithDescription("Cancel Order");
    }
}

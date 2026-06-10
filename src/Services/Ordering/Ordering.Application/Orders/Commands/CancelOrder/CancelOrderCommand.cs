using FluentValidation;

namespace Ordering.Application.Orders.Commands.CancelOrder;

public record CancelOrderCommand(Guid OrderId, string Reason)
    : ICommand<CancelOrderResult>;

public record CancelOrderResult(bool IsSuccess);

public class CancelOrderCommandValidator : AbstractValidator<CancelOrderCommand>
{
    public CancelOrderCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty().WithMessage("OrderId is required");
        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("Cancellation reason is required")
            .MaximumLength(200).WithMessage("Cancellation reason must not exceed 200 characters");
    }
}

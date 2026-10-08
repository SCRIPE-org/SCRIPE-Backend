using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for CreateHoldCommand.
/// </summary>
public sealed class CreateHoldCommandValidator : AbstractValidator<CreateHoldCommand>
{
    public CreateHoldCommandValidator()
    {
            RuleFor(v => v.ReservationId).NotEmpty();
            RuleFor(v => v.IdempotencyKey).NotEmpty();
    }
}

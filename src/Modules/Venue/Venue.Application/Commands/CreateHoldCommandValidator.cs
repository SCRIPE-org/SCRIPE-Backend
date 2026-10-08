using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for CreateHoldCommandValidator.
/// </summary>
public sealed class CreateHoldCommandValidator : AbstractValidator<CreateHoldCommand>
{
    public CreateHoldCommandValidator()
    {
            RuleFor(v => v.ReservationId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.IdempotencyKey).NotEmpty().MaximumLength(200);
        }
}

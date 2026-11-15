using Core.Application.Idempotency;
using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for CreateHoldCommand.
/// </summary>
public sealed class CreateHoldCommandValidator : AbstractValidator<CreateHoldCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CreateHoldCommandValidator"/> class.
    /// </summary>
    public CreateHoldCommandValidator()
    {
        RuleFor(v => v.ReservationId).NotEmpty();
        RuleFor(v => v.IdempotencyKey)
            .NotEmpty()
            .MaximumLength(IdempotencyConstants.MaxKeyLength);
    }
}

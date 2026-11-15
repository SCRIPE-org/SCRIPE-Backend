using Core.Application.Idempotency;
using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for ChangeReservationResourceCommand.
/// </summary>
public sealed class ChangeReservationResourceCommandValidator
    : AbstractValidator<ChangeReservationResourceCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ChangeReservationResourceCommandValidator"/> class.
    /// </summary>
    public ChangeReservationResourceCommandValidator()
    {
        RuleFor(v => v.ReservationId).NotEmpty();
        RuleFor(v => v.TargetResourceId).NotEmpty();
        RuleFor(v => v.IdempotencyKey)
            .NotEmpty()
            .MaximumLength(IdempotencyConstants.MaxKeyLength);
    }
}

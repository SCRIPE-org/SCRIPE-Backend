using Core.Application.Idempotency;
using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for CheckInReservationCommand.
/// </summary>
public sealed class CheckInReservationCommandValidator
    : AbstractValidator<CheckInReservationCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CheckInReservationCommandValidator"/> class.
    /// </summary>
    public CheckInReservationCommandValidator()
    {
        RuleFor(v => v.ReservationId).NotEmpty();
        RuleFor(v => v.IdempotencyKey)
            .NotEmpty()
            .MaximumLength(IdempotencyConstants.MaxKeyLength);
    }
}

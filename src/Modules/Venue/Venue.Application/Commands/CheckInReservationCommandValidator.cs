using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for CheckInReservationCommandValidator.
/// </summary>
public sealed class CheckInReservationCommandValidator : AbstractValidator<CheckInReservationCommand>
{
    public CheckInReservationCommandValidator()
    {
            RuleFor(v => v.ReservationId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.IdempotencyKey).NotEmpty().MaximumLength(200);
        }
}

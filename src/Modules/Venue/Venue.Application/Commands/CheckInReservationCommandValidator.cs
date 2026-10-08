using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for CheckInReservationCommand.
/// </summary>
public sealed class CheckInReservationCommandValidator : AbstractValidator<CheckInReservationCommand>
{
    public CheckInReservationCommandValidator()
    {
            RuleFor(v => v.ReservationId).NotEmpty();
            RuleFor(v => v.IdempotencyKey).NotEmpty();
    }
}

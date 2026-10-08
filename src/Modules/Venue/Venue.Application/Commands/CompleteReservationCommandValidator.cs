using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for CompleteReservationCommand.
/// </summary>
public sealed class CompleteReservationCommandValidator : AbstractValidator<CompleteReservationCommand>
{
    public CompleteReservationCommandValidator()
    {
            RuleFor(v => v.ReservationId).NotEmpty();
            RuleFor(v => v.IdempotencyKey).NotEmpty();
    }
}

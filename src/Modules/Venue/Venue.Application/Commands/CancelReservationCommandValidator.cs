using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for CancelReservationCommand.
/// </summary>
public sealed class CancelReservationCommandValidator : AbstractValidator<CancelReservationCommand>
{
    public CancelReservationCommandValidator()
    {
            RuleFor(v => v.ReservationId).NotEmpty();
            RuleFor(v => v.IdempotencyKey).NotEmpty();
            RuleFor(v => v.Reason).NotEmpty().MaximumLength(200);
    }
}

using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for CancelReservationCommandValidator.
/// </summary>
public sealed class CancelReservationCommandValidator : AbstractValidator<CancelReservationCommand>
{
    public CancelReservationCommandValidator()
    {
            RuleFor(v => v.ReservationId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.IdempotencyKey).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Reason).NotEmpty().MaximumLength(200);
        }
}

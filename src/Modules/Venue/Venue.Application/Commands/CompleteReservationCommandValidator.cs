using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for CompleteReservationCommandValidator.
/// </summary>
public sealed class CompleteReservationCommandValidator : AbstractValidator<CompleteReservationCommand>
{
    public CompleteReservationCommandValidator()
    {
            RuleFor(v => v.ReservationId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.IdempotencyKey).NotEmpty().MaximumLength(200);
        }
}

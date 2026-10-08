using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for ConfirmReservationCommandValidator.
/// </summary>
public sealed class ConfirmReservationCommandValidator : AbstractValidator<ConfirmReservationCommand>
{
    public ConfirmReservationCommandValidator()
    {
            RuleFor(v => v.ReservationId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.IdempotencyKey).NotEmpty().MaximumLength(200);
            RuleFor(v => v.PriceQuoteId).NotEmpty().MaximumLength(200);
        }
}

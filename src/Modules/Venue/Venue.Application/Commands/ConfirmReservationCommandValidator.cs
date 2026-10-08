using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for ConfirmReservationCommand.
/// </summary>
public sealed class ConfirmReservationCommandValidator : AbstractValidator<ConfirmReservationCommand>
{
    public ConfirmReservationCommandValidator()
    {
            RuleFor(v => v.ReservationId).NotEmpty();
            RuleFor(v => v.IdempotencyKey).NotEmpty();
            RuleFor(v => v.PriceQuoteId).NotEmpty();
    }
}

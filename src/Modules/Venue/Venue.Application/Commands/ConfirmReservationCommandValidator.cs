using Core.Application.Idempotency;
using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for ConfirmReservationCommand.
/// </summary>
public sealed class ConfirmReservationCommandValidator
    : AbstractValidator<ConfirmReservationCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ConfirmReservationCommandValidator"/> class.
    /// </summary>
    public ConfirmReservationCommandValidator()
    {
        RuleFor(v => v.ReservationId).NotEmpty();
        RuleFor(v => v.IdempotencyKey)
            .NotEmpty()
            .MaximumLength(IdempotencyConstants.MaxKeyLength);
        RuleFor(v => v.PriceQuoteId).NotEmpty();
    }
}

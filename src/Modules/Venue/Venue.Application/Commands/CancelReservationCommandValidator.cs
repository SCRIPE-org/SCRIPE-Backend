using Core.Application.Idempotency;
using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for CancelReservationCommand.
/// </summary>
public sealed class CancelReservationCommandValidator : AbstractValidator<CancelReservationCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CancelReservationCommandValidator"/> class.
    /// </summary>
    public CancelReservationCommandValidator()
    {
        RuleFor(v => v.ReservationId).NotEmpty();
        RuleFor(v => v.IdempotencyKey)
            .NotEmpty()
            .MaximumLength(IdempotencyConstants.MaxKeyLength);
        RuleFor(v => v.Reason).NotEmpty().MaximumLength(200);
    }
}

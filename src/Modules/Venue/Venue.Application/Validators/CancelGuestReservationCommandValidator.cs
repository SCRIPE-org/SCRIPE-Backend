using Core.Application.Idempotency;
using FluentValidation;
using Venue.Application.Commands;

namespace Venue.Application.Validators;

/// <summary>
/// Validates ambient Idempotency-Key header transport and cancellation reason constraints for guest reservation cancellations.
/// </summary>
public sealed class CancelGuestReservationCommandValidator
    : AbstractValidator<CancelGuestReservationCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CancelGuestReservationCommandValidator"/> class.
    /// </summary>
    public CancelGuestReservationCommandValidator()
    {
        RuleFor(x => x.IdempotencyKey)
            .NotEmpty()
            .WithMessage("A non-empty Idempotency-Key header is required.")
            .MaximumLength(IdempotencyConstants.MaxKeyLength);
        RuleFor(x => x.Reason).MaximumLength(500);
    }
}

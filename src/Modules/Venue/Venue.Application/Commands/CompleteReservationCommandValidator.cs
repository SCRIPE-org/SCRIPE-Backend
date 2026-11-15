using Core.Application.Idempotency;
using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for CompleteReservationCommand.
/// </summary>
public sealed class CompleteReservationCommandValidator
    : AbstractValidator<CompleteReservationCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CompleteReservationCommandValidator"/> class.
    /// </summary>
    public CompleteReservationCommandValidator()
    {
        RuleFor(v => v.ReservationId).NotEmpty();
        RuleFor(v => v.IdempotencyKey)
            .NotEmpty()
            .MaximumLength(IdempotencyConstants.MaxKeyLength);
    }
}

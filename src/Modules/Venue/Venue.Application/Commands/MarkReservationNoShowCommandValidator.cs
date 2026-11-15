using Core.Application.Idempotency;
using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for MarkReservationNoShowCommand.
/// </summary>
public sealed class MarkReservationNoShowCommandValidator
    : AbstractValidator<MarkReservationNoShowCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="MarkReservationNoShowCommandValidator"/> class.
    /// </summary>
    public MarkReservationNoShowCommandValidator()
    {
        RuleFor(v => v.ReservationId).NotEmpty();
        RuleFor(v => v.IdempotencyKey)
            .NotEmpty()
            .MaximumLength(IdempotencyConstants.MaxKeyLength);
        RuleFor(v => v.Reason).NotEmpty().MaximumLength(200);
    }
}

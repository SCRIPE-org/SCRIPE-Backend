using Core.Application.Idempotency;
using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for RescheduleReservationCommand.
/// </summary>
public sealed class RescheduleReservationCommandValidator
    : AbstractValidator<RescheduleReservationCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RescheduleReservationCommandValidator"/> class.
    /// </summary>
    public RescheduleReservationCommandValidator()
    {
        RuleFor(v => v.ReservationId).NotEmpty();
        RuleFor(v => v.ResourceId).NotEmpty();
        RuleFor(v => v.IdempotencyKey)
            .NotEmpty()
            .MaximumLength(IdempotencyConstants.MaxKeyLength);
    }
}

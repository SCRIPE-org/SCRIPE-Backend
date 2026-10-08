using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for RescheduleReservationCommand.
/// </summary>
public sealed class RescheduleReservationCommandValidator : AbstractValidator<RescheduleReservationCommand>
{
    public RescheduleReservationCommandValidator()
    {
            RuleFor(v => v.ReservationId).NotEmpty();
            RuleFor(v => v.ResourceId).NotEmpty();
            RuleFor(v => v.IdempotencyKey).NotEmpty();
    }
}

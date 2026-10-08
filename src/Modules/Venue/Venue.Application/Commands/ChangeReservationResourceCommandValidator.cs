using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for ChangeReservationResourceCommand.
/// </summary>
public sealed class ChangeReservationResourceCommandValidator : AbstractValidator<ChangeReservationResourceCommand>
{
    public ChangeReservationResourceCommandValidator()
    {
            RuleFor(v => v.ReservationId).NotEmpty();
            RuleFor(v => v.TargetResourceId).NotEmpty();
            RuleFor(v => v.IdempotencyKey).NotEmpty();
    }
}

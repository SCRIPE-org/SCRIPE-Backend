using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for ChangeReservationResourceCommandValidator.
/// </summary>
public sealed class ChangeReservationResourceCommandValidator : AbstractValidator<ChangeReservationResourceCommand>
{
    public ChangeReservationResourceCommandValidator()
    {
            RuleFor(v => v.ReservationId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.TargetResourceId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.RequestedStartUtc).NotNull();
            RuleFor(v => v.RequestedEndUtc).NotNull();
            RuleFor(v => v.IdempotencyKey).NotEmpty().MaximumLength(200);
            RuleFor(v => v.null).NotNull();
        }
}

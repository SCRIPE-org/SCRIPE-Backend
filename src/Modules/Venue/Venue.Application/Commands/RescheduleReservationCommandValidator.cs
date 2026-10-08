using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for RescheduleReservationCommandValidator.
/// </summary>
public sealed class RescheduleReservationCommandValidator : AbstractValidator<RescheduleReservationCommand>
{
    public RescheduleReservationCommandValidator()
    {
            RuleFor(v => v.ReservationId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.ResourceId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.RequestedStartUtc).NotNull();
            RuleFor(v => v.RequestedEndUtc).NotNull();
            RuleFor(v => v.IdempotencyKey).NotEmpty().MaximumLength(200);
            RuleFor(v => v.null).NotNull();
        }
}

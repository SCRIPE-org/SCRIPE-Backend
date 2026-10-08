using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for MarkReservationNoShowCommandValidator.
/// </summary>
public sealed class MarkReservationNoShowCommandValidator : AbstractValidator<MarkReservationNoShowCommand>
{
    public MarkReservationNoShowCommandValidator()
    {
            RuleFor(v => v.ReservationId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.IdempotencyKey).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Reason).NotEmpty().MaximumLength(200);
        }
}

using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for MarkReservationNoShowCommand.
/// </summary>
public sealed class MarkReservationNoShowCommandValidator : AbstractValidator<MarkReservationNoShowCommand>
{
    public MarkReservationNoShowCommandValidator()
    {
            RuleFor(v => v.ReservationId).NotEmpty();
            RuleFor(v => v.IdempotencyKey).NotEmpty();
            RuleFor(v => v.Reason).NotEmpty().MaximumLength(200);
    }
}

using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for <see cref="RequestBookingCommand"/>.
/// </summary>
public sealed class RequestBookingCommandValidator : AbstractValidator<RequestBookingCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RequestBookingCommandValidator"/> class.
    /// </summary>
    public RequestBookingCommandValidator()
    {
        RuleFor(v => v.ReservationId).NotEmpty();
        // Optional header-supplied idempotency key length is validated pre-validation in IdempotencyBehavior (ADR-040).
    }
}

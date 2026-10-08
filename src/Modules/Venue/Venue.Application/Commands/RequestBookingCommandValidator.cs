using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for RequestBookingCommand.
/// </summary>
public sealed class RequestBookingCommandValidator : AbstractValidator<RequestBookingCommand>
{
    public RequestBookingCommandValidator()
    {
            RuleFor(v => v.ReservationId).NotEmpty();
    }
}

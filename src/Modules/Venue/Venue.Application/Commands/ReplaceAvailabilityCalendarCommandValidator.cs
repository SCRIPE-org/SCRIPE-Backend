using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for ReplaceAvailabilityCalendarCommand.
/// </summary>
public sealed class ReplaceAvailabilityCalendarCommandValidator : AbstractValidator<ReplaceAvailabilityCalendarCommand>
{
    public ReplaceAvailabilityCalendarCommandValidator()
    {
            RuleFor(v => v.CalendarId).NotEmpty();
            RuleFor(v => v.TimeZoneId).NotEmpty();
            RuleFor(v => v.Windows).NotNull();
    }
}

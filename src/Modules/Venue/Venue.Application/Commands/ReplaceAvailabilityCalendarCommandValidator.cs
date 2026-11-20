using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for <see cref="ReplaceAvailabilityCalendarCommand"/>.
/// </summary>
public sealed class ReplaceAvailabilityCalendarCommandValidator
    : AbstractValidator<ReplaceAvailabilityCalendarCommand>
{
    /// <summary>
    /// Initializes validation rules for replacing an availability calendar pattern.
    /// </summary>
    public ReplaceAvailabilityCalendarCommandValidator()
    {
        RuleFor(v => v.CalendarId).NotEmpty();
        RuleFor(v => v.TimeZoneId).NotEmpty();
        RuleFor(v => v.Windows).NotNull();
        RuleFor(v => v.ExpectedVersion).GreaterThan(0);
        RuleFor(v => v.RowVersion).Must(rv => rv is null || rv.Length > 0);
    }
}

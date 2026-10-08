using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for ReplaceAvailabilityCalendarCommandValidator.
/// </summary>
public sealed class ReplaceAvailabilityCalendarCommandValidator : AbstractValidator<ReplaceAvailabilityCalendarCommand>
{
    public ReplaceAvailabilityCalendarCommandValidator()
    {
            RuleFor(v => v.CalendarId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.TimeZoneId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.EffectiveFrom).NotNull();
            RuleFor(v => v.Windows).NotNull();
            RuleFor(v => v.ExpectedVersion).NotEmpty();
        }
}

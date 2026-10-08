using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for DefineAvailabilityCommand.
/// </summary>
public sealed class DefineAvailabilityCommandValidator : AbstractValidator<DefineAvailabilityCommand>
{
    public DefineAvailabilityCommandValidator()
    {
            RuleFor(v => v.ResourceId).NotEmpty();
            RuleFor(v => v.TimeZoneId).NotEmpty();
            RuleFor(v => v.Windows).NotNull();
    }
}

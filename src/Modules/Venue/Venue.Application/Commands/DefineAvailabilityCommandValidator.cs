using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for DefineAvailabilityCommand.
/// </summary>
public sealed class DefineAvailabilityCommandValidator
    : AbstractValidator<DefineAvailabilityCommand>
{
    /// <summary>
    /// Initializes validation rules for <see cref="DefineAvailabilityCommand"/>.
    /// </summary>
    public DefineAvailabilityCommandValidator()
    {
        RuleFor(v => v.ResourceId).NotEmpty();
        RuleFor(v => v.TimeZoneId).NotEmpty();
        RuleFor(v => v.Windows).NotNull();
    }
}

using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for DefineAvailabilityCommandValidator.
/// </summary>
public sealed class DefineAvailabilityCommandValidator : AbstractValidator<DefineAvailabilityCommand>
{
    public DefineAvailabilityCommandValidator()
    {
            RuleFor(v => v.ResourceId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.TimeZoneId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.EffectiveFrom).NotNull();
            RuleFor(v => v.Windows).NotNull();
        }
}

using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for CreateSchedulableResourceCommand.
/// </summary>
public sealed class CreateSchedulableResourceCommandValidator
    : AbstractValidator<CreateSchedulableResourceCommand>
{
    /// <summary>
    /// Initializes validation rules for <see cref="CreateSchedulableResourceCommand"/>.
    /// </summary>
    public CreateSchedulableResourceCommandValidator()
    {
        RuleFor(v => v.FacilityResourceProfileId).NotEmpty();
        RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Description).MaximumLength(2000).When(v => v.Description != null);
        RuleFor(v => v.NamedUnitLabel).MaximumLength(200).When(v => v.NamedUnitLabel != null);
    }
}

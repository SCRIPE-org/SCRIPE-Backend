using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for CreateSchedulableResourceCommandValidator.
/// </summary>
public sealed class CreateSchedulableResourceCommandValidator : AbstractValidator<CreateSchedulableResourceCommand>
{
    public CreateSchedulableResourceCommandValidator()
    {
            RuleFor(v => v.FacilityResourceProfileId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(200);
            RuleFor(v => v.ParentSchedulableResourceId).MaximumLength(200);
            RuleFor(v => v.IsComposite).NotNull();
            RuleFor(v => v.NamedUnitLabel).MaximumLength(200);
            RuleFor(v => v.UnitCount).NotEmpty();
            RuleFor(v => v.AllocationMode).NotNull();
            RuleFor(v => v.MaxConcurrentUsage).NotEmpty();
            RuleFor(v => v.null).NotNull();
        }
}

using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for CreateFacilityResourceProfileCommand.
/// </summary>
public sealed class CreateFacilityResourceProfileCommandValidator
    : AbstractValidator<CreateFacilityResourceProfileCommand>
{
    /// <summary>
    /// Initializes validation rules for <see cref="CreateFacilityResourceProfileCommand"/>.
    /// </summary>
    public CreateFacilityResourceProfileCommandValidator()
    {
        RuleFor(v => v.FacilityId).NotEmpty();
        RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Description).MaximumLength(2000).When(v => v.Description != null);
        RuleFor(v => v.ResourceKindCode).NotEmpty().MaximumLength(200);
        RuleFor(v => v.UsageTypes).NotNull();
    }
}

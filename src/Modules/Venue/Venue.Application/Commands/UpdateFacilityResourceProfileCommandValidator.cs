using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for UpdateFacilityResourceProfileCommand.
/// </summary>
public sealed class UpdateFacilityResourceProfileCommandValidator
    : AbstractValidator<UpdateFacilityResourceProfileCommand>
{
    /// <summary>
    /// Initializes validation rules for <see cref="UpdateFacilityResourceProfileCommand"/>.
    /// </summary>
    public UpdateFacilityResourceProfileCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
        RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Description).MaximumLength(2000).When(v => v.Description != null);
        RuleFor(v => v.ResourceKindCode).NotEmpty().MaximumLength(200);
        RuleFor(v => v.UsageTypes).NotNull();
    }
}

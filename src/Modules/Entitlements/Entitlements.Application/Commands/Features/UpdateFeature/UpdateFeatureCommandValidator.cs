using FluentValidation;

namespace Entitlements.Application.Commands.Features.UpdateFeature;

/// <summary>
/// Validator for UpdateFeatureCommand.
/// </summary>
public sealed class UpdateFeatureCommandValidator : AbstractValidator<UpdateFeatureCommand>
{
    public UpdateFeatureCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.ValueType).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DefaultValue).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Module).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(2000).When(v => v.Description != null);
            RuleFor(v => v.DisplayNameEn).MaximumLength(200).When(v => v.DisplayNameEn != null);
            RuleFor(v => v.DisplayNameAr).MaximumLength(200).When(v => v.DisplayNameAr != null);
            RuleFor(v => v.Category).MaximumLength(200).When(v => v.Category != null);
    }
}

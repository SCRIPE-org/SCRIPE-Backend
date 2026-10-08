using FluentValidation;

namespace Entitlements.Application.Commands.Features.CreateFeature;

/// <summary>
/// Validator for CreateFeatureCommand.
/// </summary>
public sealed class CreateFeatureCommandValidator : AbstractValidator<CreateFeatureCommand>
{
    public CreateFeatureCommandValidator()
    {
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

using FluentValidation;

namespace Entitlements.Application.Commands.Features.CreateFeature;

/// <summary>
/// Validator for CreateFeatureCommandValidator.
/// </summary>
public sealed class CreateFeatureCommandValidator : AbstractValidator<CreateFeatureCommand>
{
    public CreateFeatureCommandValidator()
    {
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.ValueType).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DefaultValue).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Module).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(200);
            RuleFor(v => v.DisplayNameEn).MaximumLength(200);
            RuleFor(v => v.DisplayNameAr).MaximumLength(200);
            RuleFor(v => v.Category).MaximumLength(200);
            RuleFor(v => v.SortOrder).NotEmpty();
            RuleFor(v => v.IsMarketingOnly).NotNull();
            RuleFor(v => v.IsVisibleInUI).NotNull();
        }
}

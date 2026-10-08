using FluentValidation;

namespace Entitlements.Application.Commands.Features.UpdateFeature;

/// <summary>
/// Validator for UpdateFeatureCommandValidator.
/// </summary>
public sealed class UpdateFeatureCommandValidator : AbstractValidator<UpdateFeatureCommand>
{
    public UpdateFeatureCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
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
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}

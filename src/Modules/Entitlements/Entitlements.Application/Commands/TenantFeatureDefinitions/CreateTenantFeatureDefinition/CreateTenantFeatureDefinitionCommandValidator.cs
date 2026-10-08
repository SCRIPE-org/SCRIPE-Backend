using FluentValidation;

namespace Entitlements.Application.Commands.TenantFeatureDefinitions.CreateTenantFeatureDefinition;

/// <summary>
/// Validator for CreateTenantFeatureDefinitionCommandValidator.
/// </summary>
public sealed class CreateTenantFeatureDefinitionCommandValidator : AbstractValidator<CreateTenantFeatureDefinitionCommand>
{
    public CreateTenantFeatureDefinitionCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Key).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DisplayNameEn).MaximumLength(200);
            RuleFor(v => v.DisplayNameAr).MaximumLength(200);
            RuleFor(v => v.ValueType).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DefaultValue).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Category).MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(200);
            RuleFor(v => v.SortOrder).NotEmpty();
        }
}

using FluentValidation;

namespace Entitlements.Application.Commands.TenantFeatureDefinitions.UpdateTenantFeatureDefinition;

/// <summary>
/// Validator for UpdateTenantFeatureDefinitionCommand.
/// </summary>
public sealed class UpdateTenantFeatureDefinitionCommandValidator : AbstractValidator<UpdateTenantFeatureDefinitionCommand>
{
    public UpdateTenantFeatureDefinitionCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.Key).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DisplayNameEn).MaximumLength(200).When(v => v.DisplayNameEn != null);
            RuleFor(v => v.DisplayNameAr).MaximumLength(200).When(v => v.DisplayNameAr != null);
            RuleFor(v => v.ValueType).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DefaultValue).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Category).MaximumLength(200).When(v => v.Category != null);
            RuleFor(v => v.Description).MaximumLength(2000).When(v => v.Description != null);
    }
}

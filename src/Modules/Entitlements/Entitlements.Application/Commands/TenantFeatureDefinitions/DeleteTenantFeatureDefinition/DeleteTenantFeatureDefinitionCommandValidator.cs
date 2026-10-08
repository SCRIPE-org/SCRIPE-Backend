using FluentValidation;

namespace Entitlements.Application.Commands.TenantFeatureDefinitions.DeleteTenantFeatureDefinition;

/// <summary>
/// Validator for DeleteTenantFeatureDefinitionCommandValidator.
/// </summary>
public sealed class DeleteTenantFeatureDefinitionCommandValidator : AbstractValidator<DeleteTenantFeatureDefinitionCommand>
{
    public DeleteTenantFeatureDefinitionCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
            RuleFor(v => v.TenantId).NotEmpty().MaximumLength(200);
        }
}

using FluentValidation;

namespace Entitlements.Application.Commands.TenantFeatureDefinitions.DeleteTenantFeatureDefinition;

/// <summary>
/// Validator for DeleteTenantFeatureDefinitionCommand.
/// </summary>
public sealed class DeleteTenantFeatureDefinitionCommandValidator : AbstractValidator<DeleteTenantFeatureDefinitionCommand>
{
    public DeleteTenantFeatureDefinitionCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.TenantId).NotEmpty();
    }
}

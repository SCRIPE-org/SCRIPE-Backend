using FluentValidation;

namespace Entitlements.Application.Commands.Overrides.RemoveFeatureOverride;

/// <summary>
/// Validator for RemoveFeatureOverrideCommand.
/// </summary>
public sealed class RemoveFeatureOverrideCommandValidator : AbstractValidator<RemoveFeatureOverrideCommand>
{
    public RemoveFeatureOverrideCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.FeatureId).NotEmpty();
    }
}

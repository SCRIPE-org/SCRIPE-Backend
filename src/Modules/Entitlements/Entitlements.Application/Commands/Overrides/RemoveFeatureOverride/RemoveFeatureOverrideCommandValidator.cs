using FluentValidation;

namespace Entitlements.Application.Commands.Overrides.RemoveFeatureOverride;

/// <summary>
/// Validator for RemoveFeatureOverrideCommandValidator.
/// </summary>
public sealed class RemoveFeatureOverrideCommandValidator : AbstractValidator<RemoveFeatureOverrideCommand>
{
    public RemoveFeatureOverrideCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.FeatureId).NotEmpty().MaximumLength(200);
        }
}

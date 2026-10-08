using FluentValidation;

namespace Entitlements.Application.Commands.Overrides.SetFeatureOverride;

/// <summary>
/// Validator for SetFeatureOverrideCommandValidator.
/// </summary>
public sealed class SetFeatureOverrideCommandValidator : AbstractValidator<SetFeatureOverrideCommand>
{
    public SetFeatureOverrideCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.FeatureId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Value).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Reason).MaximumLength(200);
        }
}

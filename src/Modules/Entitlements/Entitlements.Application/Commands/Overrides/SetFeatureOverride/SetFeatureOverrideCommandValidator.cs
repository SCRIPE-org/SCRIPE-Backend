using FluentValidation;

namespace Entitlements.Application.Commands.Overrides.SetFeatureOverride;

/// <summary>
/// Validator for SetFeatureOverrideCommand.
/// </summary>
public sealed class SetFeatureOverrideCommandValidator : AbstractValidator<SetFeatureOverrideCommand>
{
    public SetFeatureOverrideCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.FeatureId).NotEmpty();
            RuleFor(v => v.Value).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Reason).MaximumLength(200).When(v => v.Reason != null);
    }
}

using FluentValidation;

namespace Entitlements.Application.Commands.Overrides.SetOverrideCost;

/// <summary>
/// Validator for SetOverrideCostCommand.
/// </summary>
public sealed class SetOverrideCostCommandValidator : AbstractValidator<SetOverrideCostCommand>
{
    public SetOverrideCostCommandValidator()
    {
            RuleFor(v => v.OverrideId).NotEmpty();
            RuleFor(v => v.Reason).MaximumLength(200).When(v => v.Reason != null);
    }
}

using FluentValidation;

namespace Entitlements.Application.Commands.Overrides.SetOverrideCost;

/// <summary>
/// Validator for SetOverrideCostCommandValidator.
/// </summary>
public sealed class SetOverrideCostCommandValidator : AbstractValidator<SetOverrideCostCommand>
{
    public SetOverrideCostCommandValidator()
    {
            RuleFor(v => v.OverrideId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.AmountUsd).NotEmpty();
            RuleFor(v => v.Reason).MaximumLength(200);
        }
}

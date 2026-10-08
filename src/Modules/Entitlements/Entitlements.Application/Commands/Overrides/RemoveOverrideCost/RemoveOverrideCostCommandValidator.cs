using FluentValidation;

namespace Entitlements.Application.Commands.Overrides.RemoveOverrideCost;

/// <summary>
/// Validator for RemoveOverrideCostCommandValidator.
/// </summary>
public sealed class RemoveOverrideCostCommandValidator : AbstractValidator<RemoveOverrideCostCommand>
{
    public RemoveOverrideCostCommandValidator()
    {
            RuleFor(v => v.OverrideId).NotEmpty().MaximumLength(200);
        }
}

using FluentValidation;

namespace Entitlements.Application.Commands.Editions.RemoveEditionFeature;

/// <summary>
/// Validator for RemoveEditionFeatureCommandValidator.
/// </summary>
public sealed class RemoveEditionFeatureCommandValidator : AbstractValidator<RemoveEditionFeatureCommand>
{
    public RemoveEditionFeatureCommandValidator()
    {
            RuleFor(v => v.EditionId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.FeatureId).NotEmpty().MaximumLength(200);
        }
}

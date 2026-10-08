using FluentValidation;

namespace Entitlements.Application.Commands.Features.DirectApplyEditionFeatures;

/// <summary>
/// Validator for DirectApplyEditionFeaturesCommandValidator.
/// </summary>
public sealed class DirectApplyEditionFeaturesCommandValidator : AbstractValidator<DirectApplyEditionFeaturesCommand>
{
    public DirectApplyEditionFeaturesCommandValidator()
    {
            RuleFor(v => v.EditionId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.FeatureValues).NotNull();
            RuleFor(v => v.(en).NotNull();
        }
}

using FluentValidation;

namespace Entitlements.Application.Commands.Features.DirectApplyEditionFeatures;

/// <summary>
/// Validator for DirectApplyEditionFeaturesCommand.
/// </summary>
public sealed class DirectApplyEditionFeaturesCommandValidator : AbstractValidator<DirectApplyEditionFeaturesCommand>
{
    public DirectApplyEditionFeaturesCommandValidator()
    {
            RuleFor(v => v.EditionId).NotEmpty();
            RuleFor(v => v.FeatureValues).NotEmpty();
    }
}

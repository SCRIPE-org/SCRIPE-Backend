using FluentValidation;

namespace Entitlements.Application.Commands.Editions.SetEditionFeature;

/// <summary>
/// Validator for SetEditionFeatureCommand.
/// </summary>
public sealed class SetEditionFeatureCommandValidator : AbstractValidator<SetEditionFeatureCommand>
{
    public SetEditionFeatureCommandValidator()
    {
            RuleFor(v => v.EditionId).NotEmpty();
            RuleFor(v => v.FeatureId).NotEmpty();
            RuleFor(v => v.Value).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DisplayLabelEn).MaximumLength(200).When(v => v.DisplayLabelEn != null);
            RuleFor(v => v.DisplayLabelAr).MaximumLength(200).When(v => v.DisplayLabelAr != null);
    }
}

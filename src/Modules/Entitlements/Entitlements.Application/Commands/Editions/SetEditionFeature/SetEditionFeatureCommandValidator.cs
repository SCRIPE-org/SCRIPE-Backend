using FluentValidation;

namespace Entitlements.Application.Commands.Editions.SetEditionFeature;

/// <summary>
/// Validator for SetEditionFeatureCommandValidator.
/// </summary>
public sealed class SetEditionFeatureCommandValidator : AbstractValidator<SetEditionFeatureCommand>
{
    public SetEditionFeatureCommandValidator()
    {
            RuleFor(v => v.EditionId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.FeatureId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Value).NotEmpty().MaximumLength(200);
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
        }
}

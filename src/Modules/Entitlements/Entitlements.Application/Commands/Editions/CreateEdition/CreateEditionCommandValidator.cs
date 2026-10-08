using FluentValidation;

namespace Entitlements.Application.Commands.Editions.CreateEdition;

/// <summary>
/// Validator for CreateEditionCommand.
/// </summary>
public sealed class CreateEditionCommandValidator : AbstractValidator<CreateEditionCommand>
{
    public CreateEditionCommandValidator()
    {
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DisplayNameEn).MaximumLength(200).When(v => v.DisplayNameEn != null);
            RuleFor(v => v.DisplayNameAr).MaximumLength(200).When(v => v.DisplayNameAr != null);
            RuleFor(v => v.Description).MaximumLength(2000).When(v => v.Description != null);
            RuleFor(v => v.Tagline).MaximumLength(200).When(v => v.Tagline != null);
            RuleFor(v => v.RecommendationLabels).MaximumLength(200).When(v => v.RecommendationLabels != null);
            RuleFor(v => v.OverflowPolicy).MaximumLength(200).When(v => v.OverflowPolicy != null);
    }
}

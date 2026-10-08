using FluentValidation;

namespace Entitlements.Application.Commands.Editions.CreateEdition;

/// <summary>
/// Validator for CreateEditionCommandValidator.
/// </summary>
public sealed class CreateEditionCommandValidator : AbstractValidator<CreateEditionCommand>
{
    public CreateEditionCommandValidator()
    {
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DisplayNameEn).MaximumLength(200);
            RuleFor(v => v.DisplayNameAr).MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(200);
            RuleFor(v => v.Tagline).MaximumLength(200);
            RuleFor(v => v.RecommendationLabels).MaximumLength(200);
            RuleFor(v => v.FallbackEditionId).MaximumLength(200);
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.true).NotNull();
            RuleFor(v => v.true).NotNull();
            RuleFor(v => v.true).NotNull();
            RuleFor(v => v.true).NotNull();
            RuleFor(v => v.14).NotNull();
            RuleFor(v => v.true).NotNull();
            RuleFor(v => v.100).NotNull();
            RuleFor(v => v.0).NotNull();
            RuleFor(v => v.-1).NotNull();
            RuleFor(v => v.0).NotNull();
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.true).NotNull();
            RuleFor(v => v.false).NotNull();
        }
}

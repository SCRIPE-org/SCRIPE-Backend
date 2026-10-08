using FluentValidation;

namespace Entitlements.Application.Commands.Editions.UpdateEdition;

/// <summary>
/// Validator for UpdateEditionCommandValidator.
/// </summary>
public sealed class UpdateEditionCommandValidator : AbstractValidator<UpdateEditionCommand>
{
    public UpdateEditionCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DisplayNameEn).MaximumLength(200);
            RuleFor(v => v.DisplayNameAr).MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(200);
            RuleFor(v => v.Tagline).MaximumLength(200);
            RuleFor(v => v.RecommendationLabels).MaximumLength(200);
            RuleFor(v => v.FallbackEditionId).MaximumLength(200);
            RuleFor(v => v.OverflowPolicy).MaximumLength(200);
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}

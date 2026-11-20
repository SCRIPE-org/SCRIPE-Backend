using FluentValidation;

namespace Identity.Application.Commands.Theme;

/// <summary>
/// Validator for UpdateThemeCommand.
/// </summary>
public sealed class UpdateThemeCommandValidator : AbstractValidator<UpdateThemeCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="UpdateThemeCommandValidator"/> class.
    /// </summary>
    public UpdateThemeCommandValidator()
    {
        RuleFor(v => v.Slug).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Name).MaximumLength(200).When(v => v.Name != null);
        RuleFor(v => v.Description).MaximumLength(2000).When(v => v.Description != null);
        RuleFor(v => v.LongDescription).MaximumLength(2000).When(v => v.LongDescription != null);
        RuleFor(v => v.AuthorName).MaximumLength(200).When(v => v.AuthorName != null);
        RuleFor(v => v.Version).MaximumLength(200).When(v => v.Version != null);
        RuleFor(v => v.Category).MaximumLength(200).When(v => v.Category != null);
        RuleFor(v => v.TargetIndustry).MaximumLength(200).When(v => v.TargetIndustry != null);
        RuleFor(v => v.Tags).NotEmpty().When(v => v.Tags != null);
        RuleFor(v => v.PreviewImageUrl).MaximumLength(200).When(v => v.PreviewImageUrl != null);
        RuleFor(v => v.PreviewDarkImageUrl)
            .MaximumLength(200)
            .When(v => v.PreviewDarkImageUrl != null);
        RuleFor(v => v.ThumbnailImageUrl).MaximumLength(200).When(v => v.ThumbnailImageUrl != null);
        RuleFor(v => v.Screenshots).NotEmpty().When(v => v.Screenshots != null);
        RuleFor(v => v.AccentColor).MaximumLength(200).When(v => v.AccentColor != null);
        RuleFor(v => v.ThemeDataJson).MaximumLength(50_000).When(v => v.ThemeDataJson != null);
        RuleFor(v => v.PricingType).MaximumLength(200).When(v => v.PricingType != null);
        RuleFor(v => v.PriceCurrency).MaximumLength(200).When(v => v.PriceCurrency != null);
        RuleFor(v => v.CompatibleLayouts).MaximumLength(200).When(v => v.CompatibleLayouts != null);
    }
}

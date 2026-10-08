using FluentValidation;

namespace Identity.Application.Queries.Theme;

/// <summary>
/// Validator for CreateThemeCommandValidator.
/// </summary>
public sealed class CreateThemeCommandValidator : AbstractValidator<CreateThemeCommand>
{
    public CreateThemeCommandValidator()
    {
        RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Slug).NotEmpty().MaximumLength(200);
            RuleFor(v => v.PricingType).NotEmpty().MaximumLength(200);
    }
}

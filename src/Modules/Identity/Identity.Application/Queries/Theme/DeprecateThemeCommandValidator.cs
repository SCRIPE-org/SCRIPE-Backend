using FluentValidation;

namespace Identity.Application.Queries.Theme;

/// <summary>
/// Validator for DeprecateThemeCommandValidator.
/// </summary>
public sealed class DeprecateThemeCommandValidator : AbstractValidator<DeprecateThemeCommand>
{
    public DeprecateThemeCommandValidator()
    {
        RuleFor(v => v.Slug).NotEmpty().MaximumLength(200);
    }
}

using FluentValidation;

namespace Identity.Application.Queries.Theme;

/// <summary>
/// Validator for ToggleThemeFavoriteCommandValidator.
/// </summary>
public sealed class ToggleThemeFavoriteCommandValidator : AbstractValidator<ToggleThemeFavoriteCommand>
{
    public ToggleThemeFavoriteCommandValidator()
    {
        RuleFor(v => v.Slug).NotEmpty().MaximumLength(200);
    }
}

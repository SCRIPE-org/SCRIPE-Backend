using FluentValidation;

namespace Identity.Application.Commands.Theme;

/// <summary>
/// Validator for ToggleThemeFavoriteCommand.
/// </summary>
public sealed class ToggleThemeFavoriteCommandValidator
    : AbstractValidator<ToggleThemeFavoriteCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ToggleThemeFavoriteCommandValidator"/> class.
    /// </summary>
    public ToggleThemeFavoriteCommandValidator()
    {
        RuleFor(v => v.Slug).NotEmpty().MaximumLength(200);
    }
}

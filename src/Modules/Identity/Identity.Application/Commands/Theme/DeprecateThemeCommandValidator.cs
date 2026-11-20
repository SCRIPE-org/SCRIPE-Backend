using FluentValidation;

namespace Identity.Application.Commands.Theme;

/// <summary>
/// Validator for DeprecateThemeCommand.
/// </summary>
public sealed class DeprecateThemeCommandValidator : AbstractValidator<DeprecateThemeCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DeprecateThemeCommandValidator"/> class.
    /// </summary>
    public DeprecateThemeCommandValidator()
    {
        RuleFor(v => v.Slug).NotEmpty().MaximumLength(200);
        RuleFor(v => v.DeprecationNotice).MaximumLength(200).When(v => v.DeprecationNotice != null);
        RuleFor(v => v.ReplacedBySlug).MaximumLength(200).When(v => v.ReplacedBySlug != null);
    }
}

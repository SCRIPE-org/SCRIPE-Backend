using FluentValidation;

namespace Identity.Application.Commands.Theme;

/// <summary>
/// Validator for DuplicateThemeCommand.
/// </summary>
public sealed class DuplicateThemeCommandValidator : AbstractValidator<DuplicateThemeCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DuplicateThemeCommandValidator"/> class.
    /// </summary>
    public DuplicateThemeCommandValidator()
    {
        RuleFor(v => v.SourceSlug).NotEmpty().MaximumLength(200);
        RuleFor(v => v.NewSlug).NotEmpty().MaximumLength(200);
        RuleFor(v => v.NewName).NotEmpty().MaximumLength(200);
    }
}

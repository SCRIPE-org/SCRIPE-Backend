using FluentValidation;

namespace Identity.Application.Commands.Theme;

/// <summary>
/// Validator for ReorderThemesCommand.
/// </summary>
public sealed class ReorderThemesCommandValidator : AbstractValidator<ReorderThemesCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ReorderThemesCommandValidator"/> class.
    /// </summary>
    public ReorderThemesCommandValidator()
    {
        RuleFor(v => v.SlugToDisplayOrder).NotEmpty();
    }
}

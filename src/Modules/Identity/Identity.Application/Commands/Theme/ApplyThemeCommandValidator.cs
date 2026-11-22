using FluentValidation;

namespace Identity.Application.Commands.Theme;

/// <summary>
/// Validator for ApplyThemeCommand.
/// </summary>
public sealed class ApplyThemeCommandValidator : AbstractValidator<ApplyThemeCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ApplyThemeCommandValidator"/> class.
    /// </summary>
    public ApplyThemeCommandValidator()
    {
        RuleFor(v => v.Slug).NotEmpty().MaximumLength(200);
    }
}

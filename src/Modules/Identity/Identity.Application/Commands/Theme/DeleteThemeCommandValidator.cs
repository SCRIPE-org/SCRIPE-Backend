using FluentValidation;

namespace Identity.Application.Commands.Theme;

/// <summary>
/// Validator for DeleteThemeCommand.
/// </summary>
public sealed class DeleteThemeCommandValidator : AbstractValidator<DeleteThemeCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DeleteThemeCommandValidator"/> class.
    /// </summary>
    public DeleteThemeCommandValidator()
    {
        RuleFor(v => v.Slug).NotEmpty().MaximumLength(200);
    }
}

using FluentValidation;

namespace Identity.Application.Queries.Theme;

/// <summary>
/// Validator for DeleteThemeCommandValidator.
/// </summary>
public sealed class DeleteThemeCommandValidator : AbstractValidator<DeleteThemeCommand>
{
    public DeleteThemeCommandValidator()
    {
        RuleFor(v => v.Slug).NotEmpty().MaximumLength(200);
    }
}

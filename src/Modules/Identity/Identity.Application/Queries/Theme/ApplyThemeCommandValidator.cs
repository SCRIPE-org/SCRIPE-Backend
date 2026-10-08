using FluentValidation;

namespace Identity.Application.Queries.Theme;

/// <summary>
/// Validator for ApplyThemeCommandValidator.
/// </summary>
public sealed class ApplyThemeCommandValidator : AbstractValidator<ApplyThemeCommand>
{
    public ApplyThemeCommandValidator()
    {
        RuleFor(v => v.Slug).NotEmpty().MaximumLength(200);
    }
}

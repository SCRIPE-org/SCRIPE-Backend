using FluentValidation;

namespace Identity.Application.Queries.Theme;

/// <summary>
/// Validator for ApplyThemeCommand.
/// </summary>
public sealed class ApplyThemeCommandValidator : AbstractValidator<ApplyThemeCommand>
{
    public ApplyThemeCommandValidator()
    {
            RuleFor(v => v.Slug).NotEmpty().MaximumLength(200);
    }
}

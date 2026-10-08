using FluentValidation;

namespace Identity.Application.Queries.Theme;

/// <summary>
/// Validator for UpdateThemeCommandValidator.
/// </summary>
public sealed class UpdateThemeCommandValidator : AbstractValidator<UpdateThemeCommand>
{
    public UpdateThemeCommandValidator()
    {
        RuleFor(v => v.Slug).NotEmpty().MaximumLength(200);
    }
}

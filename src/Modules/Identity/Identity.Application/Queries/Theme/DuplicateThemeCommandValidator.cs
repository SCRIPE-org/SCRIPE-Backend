using FluentValidation;

namespace Identity.Application.Queries.Theme;

/// <summary>
/// Validator for DuplicateThemeCommandValidator.
/// </summary>
public sealed class DuplicateThemeCommandValidator : AbstractValidator<DuplicateThemeCommand>
{
    public DuplicateThemeCommandValidator()
    {
        RuleFor(v => v.SourceSlug).NotEmpty().MaximumLength(200);
            RuleFor(v => v.NewSlug).NotEmpty().MaximumLength(200);
            RuleFor(v => v.NewName).NotEmpty().MaximumLength(200);
    }
}

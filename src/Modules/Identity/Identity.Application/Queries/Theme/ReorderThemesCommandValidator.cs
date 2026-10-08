using FluentValidation;

namespace Identity.Application.Queries.Theme;

/// <summary>
/// Validator for ReorderThemesCommand.
/// </summary>
public sealed class ReorderThemesCommandValidator : AbstractValidator<ReorderThemesCommand>
{
    public ReorderThemesCommandValidator()
    {
            RuleFor(v => v.SlugToDisplayOrder).NotEmpty();
    }
}

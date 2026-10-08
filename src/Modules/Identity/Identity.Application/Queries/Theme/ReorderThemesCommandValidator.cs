using FluentValidation;

namespace Identity.Application.Queries.Theme;

/// <summary>
/// Validator for ReorderThemesCommandValidator.
/// </summary>
public sealed class ReorderThemesCommandValidator : AbstractValidator<ReorderThemesCommand>
{
    public ReorderThemesCommandValidator()
    {
        // No validation rules necessary
    }
}

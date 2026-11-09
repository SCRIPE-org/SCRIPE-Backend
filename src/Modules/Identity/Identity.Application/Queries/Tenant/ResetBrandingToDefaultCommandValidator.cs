using FluentValidation;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Validator for ResetBrandingToDefaultCommand.
/// </summary>
public sealed class ResetBrandingToDefaultCommandValidator
    : AbstractValidator<ResetBrandingToDefaultCommand>
{
    public ResetBrandingToDefaultCommandValidator()
    {
        // Specific rules were not generated
    }
}

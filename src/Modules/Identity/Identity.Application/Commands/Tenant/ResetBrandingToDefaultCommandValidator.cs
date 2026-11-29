using FluentValidation;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Validator for ResetBrandingToDefaultCommand.
/// </summary>
public sealed class ResetBrandingToDefaultCommandValidator
    : AbstractValidator<ResetBrandingToDefaultCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ResetBrandingToDefaultCommandValidator"/> class.
    /// </summary>
    public ResetBrandingToDefaultCommandValidator()
    {
        // Specific rules were not generated
    }
}

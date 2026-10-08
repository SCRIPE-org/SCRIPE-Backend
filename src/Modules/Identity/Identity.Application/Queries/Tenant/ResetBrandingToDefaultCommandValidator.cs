using FluentValidation;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Validator for ResetBrandingToDefaultCommandValidator.
/// </summary>
public sealed class ResetBrandingToDefaultCommandValidator : AbstractValidator<ResetBrandingToDefaultCommand>
{
    public ResetBrandingToDefaultCommandValidator()
    {
            RuleFor(v => v.Type).NotNull();
        }
}

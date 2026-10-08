using FluentValidation;

namespace Identity.Application.Commands.IdentityContext;

/// <summary>
/// Validator for SwitchTenantContextCommandValidator.
/// </summary>
public sealed class SwitchTenantContextCommandValidator : AbstractValidator<SwitchTenantContextCommand>
{
    public SwitchTenantContextCommandValidator()
    {
            RuleFor(v => v.TargetTenantId).NotEmpty().MaximumLength(200);
        }
}

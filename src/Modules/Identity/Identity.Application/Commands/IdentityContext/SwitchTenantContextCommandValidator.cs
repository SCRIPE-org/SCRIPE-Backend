using FluentValidation;

namespace Identity.Application.Commands.IdentityContext;

/// <summary>
/// Validator for SwitchTenantContextCommand.
/// </summary>
public sealed class SwitchTenantContextCommandValidator : AbstractValidator<SwitchTenantContextCommand>
{
    public SwitchTenantContextCommandValidator()
    {
            RuleFor(v => v.TargetTenantId).NotEmpty();
    }
}

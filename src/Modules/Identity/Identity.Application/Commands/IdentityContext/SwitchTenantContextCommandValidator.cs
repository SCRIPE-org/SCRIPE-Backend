using FluentValidation;

namespace Identity.Application.Commands.IdentityContext;

/// <summary>
/// Validator for SwitchTenantContextCommand.
/// </summary>
public sealed class SwitchTenantContextCommandValidator
    : AbstractValidator<SwitchTenantContextCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SwitchTenantContextCommandValidator"/> class.
    /// </summary>
    public SwitchTenantContextCommandValidator()
    {
        RuleFor(v => v.TargetTenantId).NotEmpty();
    }
}

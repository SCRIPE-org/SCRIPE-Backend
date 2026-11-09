using FluentValidation;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Validator for RollbackTenantCreationCommand.
/// </summary>
public sealed class RollbackTenantCreationCommandValidator
    : AbstractValidator<RollbackTenantCreationCommand>
{
    public RollbackTenantCreationCommandValidator()
    {
        RuleFor(v => v.TenantId).NotEmpty();
    }
}

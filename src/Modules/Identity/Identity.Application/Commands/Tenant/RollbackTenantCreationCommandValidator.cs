using FluentValidation;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Validator for RollbackTenantCreationCommandValidator.
/// </summary>
public sealed class RollbackTenantCreationCommandValidator : AbstractValidator<RollbackTenantCreationCommand>
{
    public RollbackTenantCreationCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty().MaximumLength(200);
        }
}

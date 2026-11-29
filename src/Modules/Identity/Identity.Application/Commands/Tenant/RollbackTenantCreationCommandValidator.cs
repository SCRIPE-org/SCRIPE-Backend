using FluentValidation;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Validator for RollbackTenantCreationCommand.
/// </summary>
public sealed class RollbackTenantCreationCommandValidator
    : AbstractValidator<RollbackTenantCreationCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RollbackTenantCreationCommandValidator"/> class.
    /// </summary>
    public RollbackTenantCreationCommandValidator()
    {
        RuleFor(v => v.TenantId).NotEmpty();
    }
}

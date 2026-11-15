using FluentValidation;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Validator for RollbackTenantSettingsCommand.
/// </summary>
public sealed class RollbackTenantSettingsCommandValidator
    : AbstractValidator<RollbackTenantSettingsCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RollbackTenantSettingsCommandValidator"/> class.
    /// </summary>
    public RollbackTenantSettingsCommandValidator()
    {
        // Specific rules were not generated
    }
}

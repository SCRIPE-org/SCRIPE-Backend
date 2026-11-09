using FluentValidation;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Validator for RollbackTenantSettingsCommand.
/// </summary>
public sealed class RollbackTenantSettingsCommandValidator
    : AbstractValidator<RollbackTenantSettingsCommand>
{
    public RollbackTenantSettingsCommandValidator()
    {
        // Specific rules were not generated
    }
}

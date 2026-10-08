using FluentValidation;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Validator for RollbackTenantSettingsCommandValidator.
/// </summary>
public sealed class RollbackTenantSettingsCommandValidator : AbstractValidator<RollbackTenantSettingsCommand>
{
    public RollbackTenantSettingsCommandValidator()
    {
            RuleFor(v => v.TargetVersion).NotEmpty();
        }
}

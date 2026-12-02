using FluentValidation;

namespace CustomFields.Application.Commands;

/// <summary>
/// Validator for StartTenantRewrapMigrationCommand.
/// </summary>
public sealed class StartTenantRewrapMigrationCommandValidator
    : AbstractValidator<StartTenantRewrapMigrationCommand>
{
    public StartTenantRewrapMigrationCommandValidator()
    {
        RuleFor(v => v.TenantCode).MaximumLength(200).When(v => v.TenantCode != null);
    }
}

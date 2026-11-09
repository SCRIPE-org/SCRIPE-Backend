using FluentValidation;

namespace CustomFields.Application.Commands;

/// <summary>
/// Validator for CancelTenantRewrapMigrationCommand.
/// </summary>
public sealed class CancelTenantRewrapMigrationCommandValidator
    : AbstractValidator<CancelTenantRewrapMigrationCommand>
{
    public CancelTenantRewrapMigrationCommandValidator()
    {
        RuleFor(v => v.SessionId).NotEmpty();
    }
}

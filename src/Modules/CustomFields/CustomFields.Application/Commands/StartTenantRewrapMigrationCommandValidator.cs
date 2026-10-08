using FluentValidation;

namespace CustomFields.Application.Commands;

/// <summary>
/// Validator for StartTenantRewrapMigrationCommandValidator.
/// </summary>
public sealed class StartTenantRewrapMigrationCommandValidator : AbstractValidator<StartTenantRewrapMigrationCommand>
{
    public StartTenantRewrapMigrationCommandValidator()
    {
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.250).NotNull();
            RuleFor(v => v.20).NotNull();
        }
}

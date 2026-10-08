using FluentValidation;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Validator for TransferAdminCommandValidator.
/// </summary>
public sealed class TransferAdminCommandValidator : AbstractValidator<TransferAdminCommand>
{
    public TransferAdminCommandValidator()
    {
            RuleFor(v => v.AdminId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.TargetTenantId).MaximumLength(200);
            RuleFor(v => v.TargetRoleId).NotEmpty().MaximumLength(200);
        }
}

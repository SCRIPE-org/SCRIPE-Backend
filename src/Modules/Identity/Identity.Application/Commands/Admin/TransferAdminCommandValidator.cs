using FluentValidation;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Validator for TransferAdminCommand.
/// </summary>
public sealed class TransferAdminCommandValidator : AbstractValidator<TransferAdminCommand>
{
    public TransferAdminCommandValidator()
    {
            RuleFor(v => v.AdminId).NotEmpty();
            RuleFor(v => v.TargetRoleId).NotEmpty();
    }
}

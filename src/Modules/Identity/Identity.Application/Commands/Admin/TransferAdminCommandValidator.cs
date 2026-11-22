using FluentValidation;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Validator for TransferAdminCommand.
/// </summary>
public sealed class TransferAdminCommandValidator : AbstractValidator<TransferAdminCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="TransferAdminCommandValidator"/> class.
    /// </summary>
    public TransferAdminCommandValidator()
    {
        RuleFor(v => v.AdminId).NotEmpty();
        RuleFor(v => v.TargetRoleId).NotEmpty();
    }
}

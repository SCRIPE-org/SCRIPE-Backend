using FluentValidation;

namespace Identity.Application.Commands.User;

/// <summary>
/// Validator for TransferAdminCommand.
/// </summary>
public sealed class TransferUserCommandValidator : AbstractValidator<TransferUserCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="TransferAdminCommandValidator"/> class.
    /// </summary>
    public TransferUserCommandValidator()
    {
        RuleFor(v => v.AdminId).NotEmpty();
        RuleFor(v => v.TargetRoleId).NotEmpty();
    }
}

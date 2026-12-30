using FluentValidation;

namespace Identity.Application.Commands.User;

/// <summary>
/// Validator for TransferUserCommand.
/// </summary>
public sealed class TransferUserCommandValidator : AbstractValidator<TransferUserCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="TransferUserCommandValidator"/> class.
    /// </summary>
    public TransferUserCommandValidator()
    {
        RuleFor(v => v.UserId).NotEmpty();
        RuleFor(v => v.TargetRoleId).NotEmpty();
    }
}

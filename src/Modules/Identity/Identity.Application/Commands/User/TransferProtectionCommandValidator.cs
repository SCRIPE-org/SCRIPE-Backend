using FluentValidation;

namespace Identity.Application.Commands.User;

/// <summary>
/// Validator for TransferProtectionCommand.
/// </summary>
public sealed class TransferProtectionCommandValidator
    : AbstractValidator<TransferProtectionCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="TransferProtectionCommandValidator"/> class.
    /// </summary>
    public TransferProtectionCommandValidator()
    {
        RuleFor(v => v.ToAdminId).NotEmpty();
    }
}

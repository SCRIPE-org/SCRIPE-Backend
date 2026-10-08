using FluentValidation;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Validator for TransferProtectionCommandValidator.
/// </summary>
public sealed class TransferProtectionCommandValidator : AbstractValidator<TransferProtectionCommand>
{
    public TransferProtectionCommandValidator()
    {
            RuleFor(v => v.ToAdminId).NotEmpty().MaximumLength(200);
        }
}

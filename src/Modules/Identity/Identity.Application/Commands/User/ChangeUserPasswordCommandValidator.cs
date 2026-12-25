using FluentValidation;

namespace Identity.Application.Commands.User;

/// <summary>
/// Validator for ChangeAdminPasswordCommand.
/// </summary>
public sealed class ChangeUserPasswordCommandValidator
    : AbstractValidator<ChangeUserPasswordCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ChangeAdminPasswordCommandValidator"/> class.
    /// </summary>
    public ChangeUserPasswordCommandValidator()
    {
        RuleFor(v => v.AdminId).NotEmpty();
        RuleFor(v => v.CurrentPassword).MaximumLength(200).When(v => v.CurrentPassword != null);
        RuleFor(v => v.NewPassword).NotEmpty().MaximumLength(200);
        RuleFor(v => v.TwoFactorCode).MaximumLength(200).When(v => v.TwoFactorCode != null);
    }
}

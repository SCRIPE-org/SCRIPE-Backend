using FluentValidation;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Validator for ChangeAdminPasswordCommand.
/// </summary>
public sealed class ChangeAdminPasswordCommandValidator
    : AbstractValidator<ChangeAdminPasswordCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ChangeAdminPasswordCommandValidator"/> class.
    /// </summary>
    public ChangeAdminPasswordCommandValidator()
    {
        RuleFor(v => v.AdminId).NotEmpty();
        RuleFor(v => v.CurrentPassword).MaximumLength(200).When(v => v.CurrentPassword != null);
        RuleFor(v => v.NewPassword).NotEmpty().MaximumLength(200);
        RuleFor(v => v.TwoFactorCode).MaximumLength(200).When(v => v.TwoFactorCode != null);
    }
}

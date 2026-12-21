using FluentValidation;

namespace Identity.Application.Commands.CustomerAccount;

/// <summary>
/// Validator for <see cref="ChangeCustomerAccountPasswordCommand"/>.
/// </summary>
public sealed class ChangeCustomerAccountPasswordCommandValidator
    : AbstractValidator<ChangeCustomerAccountPasswordCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ChangeCustomerAccountPasswordCommandValidator"/> class.
    /// </summary>
    public ChangeCustomerAccountPasswordCommandValidator()
    {
        RuleFor(v => v.CurrentPassword).NotEmpty().MaximumLength(200);
        RuleFor(v => v.NewPassword).NotEmpty().MaximumLength(200);
        RuleFor(v => v.ConfirmPassword)
            .Equal(v => v.NewPassword)
            .WithMessage("New password and confirmation password must match.")
            .When(v => v.ConfirmPassword is not null);
        RuleFor(v => v.TwoFactorCode).MaximumLength(200).When(v => v.TwoFactorCode != null);
    }
}

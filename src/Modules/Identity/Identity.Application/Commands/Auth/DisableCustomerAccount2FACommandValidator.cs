using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for DisableCustomerAccount2FACommand.
/// </summary>
public sealed class DisableCustomerAccount2FACommandValidator
    : AbstractValidator<DisableCustomerAccount2FACommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DisableCustomerAccount2FACommandValidator"/> class.
    /// </summary>
    public DisableCustomerAccount2FACommandValidator()
    {
        RuleFor(v => v.CustomerAccountId).NotEmpty();
        RuleFor(v => v.Password).MaximumLength(200).When(v => v.Password != null);
        RuleFor(v => v.TwoFactorCode).MaximumLength(200).When(v => v.TwoFactorCode != null);
    }
}

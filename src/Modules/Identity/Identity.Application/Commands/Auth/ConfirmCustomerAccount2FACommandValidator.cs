using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for ConfirmCustomerAccount2FACommand.
/// </summary>
public sealed class ConfirmCustomerAccount2FACommandValidator
    : AbstractValidator<ConfirmCustomerAccount2FACommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ConfirmCustomerAccount2FACommandValidator"/> class.
    /// </summary>
    public ConfirmCustomerAccount2FACommandValidator()
    {
        RuleFor(v => v.CustomerAccountId).NotEmpty();
        RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
    }
}

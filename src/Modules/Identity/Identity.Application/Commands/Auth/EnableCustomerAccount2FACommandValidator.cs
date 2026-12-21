using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for EnableCustomerAccount2FACommand.
/// </summary>
public sealed class EnableCustomerAccount2FACommandValidator
    : AbstractValidator<EnableCustomerAccount2FACommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="EnableCustomerAccount2FACommandValidator"/> class.
    /// </summary>
    public EnableCustomerAccount2FACommandValidator()
    {
        RuleFor(v => v.CustomerAccountId).NotEmpty();
    }
}

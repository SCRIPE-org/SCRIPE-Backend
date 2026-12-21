using FluentValidation;

namespace Identity.Application.Commands.CustomerAccount;

/// <summary>
/// Validator for RegisterCustomerAccountCommand.
/// </summary>
public sealed class RegisterCustomerAccountCommandValidator
    : AbstractValidator<RegisterCustomerAccountCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RegisterCustomerAccountCommandValidator"/> class.
    /// </summary>
    public RegisterCustomerAccountCommandValidator()
    {
        RuleFor(v => v.Username).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Password).NotEmpty().MaximumLength(128);
        RuleFor(v => v.Email).MaximumLength(200).When(v => v.Email != null);
        RuleFor(v => v.PhoneNumber).MaximumLength(200).When(v => v.PhoneNumber != null);
        RuleFor(v => v.TenantCode).NotEmpty().MaximumLength(200);
    }
}

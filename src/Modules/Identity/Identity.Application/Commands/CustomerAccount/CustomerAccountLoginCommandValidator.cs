using FluentValidation;

namespace Identity.Application.Commands.CustomerAccount;

/// <summary>
/// Validator for CustomerAccountLoginCommand.
/// </summary>
public sealed class CustomerAccountLoginCommandValidator
    : AbstractValidator<CustomerAccountLoginCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CustomerAccountLoginCommandValidator"/> class.
    /// </summary>
    public CustomerAccountLoginCommandValidator()
    {
        RuleFor(v => v.Username).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Password).NotEmpty().MaximumLength(200);
        RuleFor(v => v.IpAddress).MaximumLength(200).When(v => v.IpAddress != null);
    }
}

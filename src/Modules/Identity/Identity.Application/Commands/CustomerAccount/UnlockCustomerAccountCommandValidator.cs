using FluentValidation;

namespace Identity.Application.Commands.CustomerAccount;

/// <summary>
/// Validator for UnlockCustomerAccountCommand.
/// </summary>
public sealed class UnlockCustomerAccountCommandValidator
    : AbstractValidator<UnlockCustomerAccountCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="UnlockCustomerAccountCommandValidator"/> class.
    /// </summary>
    public UnlockCustomerAccountCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
        RuleFor(v => v.Reason).MaximumLength(500).When(v => v.Reason != null);
    }
}

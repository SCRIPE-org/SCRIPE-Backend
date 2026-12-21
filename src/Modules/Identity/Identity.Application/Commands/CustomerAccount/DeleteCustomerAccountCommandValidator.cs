using FluentValidation;

namespace Identity.Application.Commands.CustomerAccount;

/// <summary>
/// Validator for DeleteCustomerAccountCommand.
/// </summary>
public sealed class DeleteCustomerAccountCommandValidator
    : AbstractValidator<DeleteCustomerAccountCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DeleteCustomerAccountCommandValidator"/> class.
    /// </summary>
    public DeleteCustomerAccountCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
    }
}

using FluentValidation;

namespace Identity.Application.Commands.CustomerAccount;

/// <summary>
/// Validator for BulkDeleteCustomerAccountsCommand.
/// </summary>
public sealed class BulkDeleteCustomerAccountsCommandValidator
    : AbstractValidator<BulkDeleteCustomerAccountsCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="BulkDeleteCustomerAccountsCommandValidator"/> class.
    /// </summary>
    public BulkDeleteCustomerAccountsCommandValidator()
    {
        RuleFor(v => v.Search).MaximumLength(200).When(v => v.Search != null);
    }
}

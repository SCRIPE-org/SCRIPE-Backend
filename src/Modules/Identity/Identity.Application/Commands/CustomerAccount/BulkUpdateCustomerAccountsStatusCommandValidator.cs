using FluentValidation;

namespace Identity.Application.Commands.CustomerAccount;

/// <summary>
/// Validator for BulkUpdateCustomerAccountsStatusCommand.
/// </summary>
public sealed class BulkUpdateCustomerAccountsStatusCommandValidator
    : AbstractValidator<BulkUpdateCustomerAccountsStatusCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="BulkUpdateCustomerAccountsStatusCommandValidator"/> class.
    /// </summary>
    public BulkUpdateCustomerAccountsStatusCommandValidator()
    {
        RuleFor(v => v.Search).MaximumLength(200).When(v => v.Search != null);
    }
}

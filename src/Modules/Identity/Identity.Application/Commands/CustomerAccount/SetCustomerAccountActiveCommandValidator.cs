using FluentValidation;

namespace Identity.Application.Commands.CustomerAccount;

/// <summary>
/// Validator for SetCustomerAccountActiveCommand.
/// </summary>
public sealed class SetCustomerAccountActiveCommandValidator
    : AbstractValidator<SetCustomerAccountActiveCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SetCustomerAccountActiveCommandValidator"/> class.
    /// </summary>
    public SetCustomerAccountActiveCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
    }
}

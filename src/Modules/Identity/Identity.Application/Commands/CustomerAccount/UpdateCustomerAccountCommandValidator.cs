using FluentValidation;

namespace Identity.Application.Commands.CustomerAccount;

/// <summary>
/// Validator for UpdateCustomerAccountCommand.
/// </summary>
public sealed class UpdateCustomerAccountCommandValidator
    : AbstractValidator<UpdateCustomerAccountCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="UpdateCustomerAccountCommandValidator"/> class.
    /// </summary>
    public UpdateCustomerAccountCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
        RuleFor(v => v.FirstName).MaximumLength(200).When(v => v.FirstName != null);
        RuleFor(v => v.LastName).MaximumLength(200).When(v => v.LastName != null);
        RuleFor(v => v.MiddleName).MaximumLength(200).When(v => v.MiddleName != null);
        RuleFor(v => v.Country).MaximumLength(200).When(v => v.Country != null);
        RuleFor(v => v.Government).MaximumLength(200).When(v => v.Government != null);
        RuleFor(v => v.City).MaximumLength(200).When(v => v.City != null);
        RuleFor(v => v.Notes).MaximumLength(2000).When(v => v.Notes != null);
    }
}

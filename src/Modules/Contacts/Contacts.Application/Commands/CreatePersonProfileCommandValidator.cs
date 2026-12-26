using FluentValidation;

namespace Contacts.Application.Commands;

/// <summary>
/// Validator for CreatePartyPersonCommand.
/// </summary>
public sealed class CreatePersonProfileCommandValidator
    : AbstractValidator<CreatePartyPersonCommand>
{
    public CreatePersonProfileCommandValidator()
    {
        RuleFor(v => v.ContactId).NotEmpty();
        RuleFor(v => v.FirstName).NotEmpty().MaximumLength(200);
        RuleFor(v => v.LastName).NotEmpty().MaximumLength(200);
    }
}

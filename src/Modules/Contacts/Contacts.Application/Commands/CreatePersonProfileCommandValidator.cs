using FluentValidation;

namespace Contacts.Application.Commands;

/// <summary>
/// Validator for CreatePartyPersonCommand.
/// </summary>
public sealed class CreatePartyPersonCommandValidator : AbstractValidator<CreatePartyPersonCommand>
{
    public CreatePartyPersonCommandValidator()
    {
        RuleFor(v => v.ContactId).NotEmpty();
        RuleFor(v => v.FirstName).NotEmpty().MaximumLength(200);
        RuleFor(v => v.LastName).NotEmpty().MaximumLength(200);
    }
}

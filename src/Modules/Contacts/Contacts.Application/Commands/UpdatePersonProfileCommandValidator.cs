using FluentValidation;

namespace Contacts.Application.Commands;

/// <summary>
/// Validator for UpdatePartyPersonCommand.
/// </summary>
public sealed class UpdatePartyPersonCommandValidator : AbstractValidator<UpdatePartyPersonCommand>
{
    public UpdatePartyPersonCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
        RuleFor(v => v.ContactId).NotEmpty();
        RuleFor(v => v.FirstName).MaximumLength(200);
        RuleFor(v => v.LastName).MaximumLength(200);
    }
}

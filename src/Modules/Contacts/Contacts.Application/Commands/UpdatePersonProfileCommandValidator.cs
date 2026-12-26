using FluentValidation;

namespace Contacts.Application.Commands;

/// <summary>
/// Validator for UpdatePersonProfileCommand.
/// </summary>
public sealed class UpdatePersonProfileCommandValidator
    : AbstractValidator<UpdatePersonProfileCommand>
{
    public UpdatePersonProfileCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
        RuleFor(v => v.ContactId).NotEmpty();
        RuleFor(v => v.FirstName).MaximumLength(200);
        RuleFor(v => v.LastName).MaximumLength(200);
    }
}

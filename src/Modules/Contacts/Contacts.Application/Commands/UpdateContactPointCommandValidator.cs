using FluentValidation;

namespace Contacts.Application.Commands;

/// <summary>
/// Validator for UpdateContactPointCommand.
/// </summary>
public sealed class UpdateContactPointCommandValidator
    : AbstractValidator<UpdateContactPointCommand>
{
    public UpdateContactPointCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
        RuleFor(v => v.ContactId).NotEmpty();
        RuleFor(v => v.Type).IsInEnum();
        RuleFor(v => v.Value).NotEmpty().MaximumLength(300);
    }
}

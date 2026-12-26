using FluentValidation;

namespace Contacts.Application.Commands;

/// <summary>
/// Validator for UpdateContactRoleCommand.
/// </summary>
public sealed class UpdateContactRoleCommandValidator : AbstractValidator<UpdateContactRoleCommand>
{
    public UpdateContactRoleCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
        RuleFor(v => v.ContactId).NotEmpty();
    }
}

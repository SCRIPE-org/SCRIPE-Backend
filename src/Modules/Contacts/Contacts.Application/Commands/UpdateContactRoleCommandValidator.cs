using FluentValidation;

namespace Contacts.Application.Commands;

/// <summary>
/// Validator for UpdatePartyRoleCommand.
/// </summary>
public sealed class UpdateContactRoleCommandValidator : AbstractValidator<UpdatePartyRoleCommand>
{
    public UpdateContactRoleCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
        RuleFor(v => v.ContactId).NotEmpty();
    }
}

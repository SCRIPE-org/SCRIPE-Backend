using FluentValidation;

namespace Contacts.Application.Commands;

/// <summary>
/// Validator for UpdatePartyRoleCommand.
/// </summary>
public sealed class UpdatePartyRoleCommandValidator : AbstractValidator<UpdatePartyRoleCommand>
{
    public UpdatePartyRoleCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
        RuleFor(v => v.ContactId).NotEmpty();
    }
}

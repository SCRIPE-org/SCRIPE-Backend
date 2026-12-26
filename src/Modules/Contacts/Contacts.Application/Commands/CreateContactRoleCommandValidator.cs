using FluentValidation;

namespace Contacts.Application.Commands;

/// <summary>
/// Validator for CreatePartyRoleCommand.
/// </summary>
public sealed class CreateContactRoleCommandValidator : AbstractValidator<CreatePartyRoleCommand>
{
    public CreateContactRoleCommandValidator()
    {
        RuleFor(v => v.ContactId).NotEmpty();
    }
}

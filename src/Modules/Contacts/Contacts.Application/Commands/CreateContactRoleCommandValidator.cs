using FluentValidation;

namespace Contacts.Application.Commands;

/// <summary>
/// Validator for CreatePartyRoleCommand.
/// </summary>
public sealed class CreatePartyRoleCommandValidator : AbstractValidator<CreatePartyRoleCommand>
{
    public CreatePartyRoleCommandValidator()
    {
        RuleFor(v => v.ContactId).NotEmpty();
    }
}

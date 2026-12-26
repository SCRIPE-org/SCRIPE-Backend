using FluentValidation;

namespace Contacts.Application.Commands;

/// <summary>
/// Validator for CreateContactRoleCommand.
/// </summary>
public sealed class CreateContactRoleCommandValidator : AbstractValidator<CreateContactRoleCommand>
{
    public CreateContactRoleCommandValidator()
    {
        RuleFor(v => v.ContactId).NotEmpty();
    }
}

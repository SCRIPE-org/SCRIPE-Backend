using FluentValidation;

namespace Contacts.Application.Commands;

/// <summary>
/// Validator for DeletePartyPersonCommand.
/// </summary>
public sealed class DeletePersonProfileCommandValidator
    : AbstractValidator<DeletePartyPersonCommand>
{
    public DeletePersonProfileCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
    }
}

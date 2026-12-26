using FluentValidation;

namespace Contacts.Application.Commands;

/// <summary>
/// Validator for DeletePersonProfileCommand.
/// </summary>
public sealed class DeletePersonProfileCommandValidator
    : AbstractValidator<DeletePersonProfileCommand>
{
    public DeletePersonProfileCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
    }
}

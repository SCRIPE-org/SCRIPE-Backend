using FluentValidation;

namespace Contacts.Application.Commands;

/// <summary>
/// Validator for DeleteMergeCandidateCommand.
/// </summary>
public sealed class DeleteMergeCandidateCommandValidator
    : AbstractValidator<DeleteMergeCandidateCommand>
{
    public DeleteMergeCandidateCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
    }
}

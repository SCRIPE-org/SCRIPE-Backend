using FluentValidation;

namespace Contacts.Application.Commands;

/// <summary>
/// Validator for CreateMergeCandidateCommand.
/// </summary>
public sealed class CreateMergeCandidateCommandValidator
    : AbstractValidator<CreateMergeCandidateCommand>
{
    public CreateMergeCandidateCommandValidator()
    {
        RuleFor(v => v.PrimaryContactId).NotEmpty();
        RuleFor(v => v.DuplicateContactId).NotEmpty();
        RuleFor(v => v.Reason).MaximumLength(200).When(v => v.Reason != null);
    }
}

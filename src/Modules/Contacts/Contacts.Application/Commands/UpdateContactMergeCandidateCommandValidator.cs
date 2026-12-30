using FluentValidation;

namespace Contacts.Application.Commands;

/// <summary>
/// Validator for UpdateMergeCandidateCommand.
/// </summary>
public sealed class UpdateMergeCandidateCommandValidator
    : AbstractValidator<UpdateMergeCandidateCommand>
{
    public UpdateMergeCandidateCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
        RuleFor(v => v.PrimaryContactId).NotEmpty();
        RuleFor(v => v.DuplicateContactId).NotEmpty();
        RuleFor(v => v.Reason).MaximumLength(200).When(v => v.Reason != null);
    }
}

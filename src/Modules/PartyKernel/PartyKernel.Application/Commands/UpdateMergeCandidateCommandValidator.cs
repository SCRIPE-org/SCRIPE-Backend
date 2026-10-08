using FluentValidation;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Validator for UpdateMergeCandidateCommand.
/// </summary>
public sealed class UpdateMergeCandidateCommandValidator : AbstractValidator<UpdateMergeCandidateCommand>
{
    public UpdateMergeCandidateCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.PrimaryPartyId).NotEmpty();
            RuleFor(v => v.DuplicatePartyId).NotEmpty();
            RuleFor(v => v.Reason).MaximumLength(200).When(v => v.Reason != null);
    }
}

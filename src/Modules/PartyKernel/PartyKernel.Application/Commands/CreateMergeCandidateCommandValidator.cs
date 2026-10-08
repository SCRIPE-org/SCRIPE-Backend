using FluentValidation;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Validator for CreateMergeCandidateCommand.
/// </summary>
public sealed class CreateMergeCandidateCommandValidator : AbstractValidator<CreateMergeCandidateCommand>
{
    public CreateMergeCandidateCommandValidator()
    {
            RuleFor(v => v.PrimaryPartyId).NotEmpty();
            RuleFor(v => v.DuplicatePartyId).NotEmpty();
            RuleFor(v => v.Reason).MaximumLength(200).When(v => v.Reason != null);
    }
}

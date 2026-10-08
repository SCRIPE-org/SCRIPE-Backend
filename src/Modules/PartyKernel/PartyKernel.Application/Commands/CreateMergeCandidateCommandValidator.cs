using FluentValidation;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Validator for CreateMergeCandidateCommandValidator.
/// </summary>
public sealed class CreateMergeCandidateCommandValidator : AbstractValidator<CreateMergeCandidateCommand>
{
    public CreateMergeCandidateCommandValidator()
    {
            RuleFor(v => v.PrimaryPartyId).NotEmpty();
            RuleFor(v => v.DuplicatePartyId).NotEmpty();
            RuleFor(v => v.Status).NotNull();
            RuleFor(v => v.MatchScore).NotEmpty();
            RuleFor(v => v.Reason).MaximumLength(200);
        }
}

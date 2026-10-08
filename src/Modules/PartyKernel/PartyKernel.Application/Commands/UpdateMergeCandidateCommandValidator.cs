using FluentValidation;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Validator for UpdateMergeCandidateCommandValidator.
/// </summary>
public sealed class UpdateMergeCandidateCommandValidator : AbstractValidator<UpdateMergeCandidateCommand>
{
    public UpdateMergeCandidateCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
            RuleFor(v => v.PrimaryPartyId).NotEmpty();
            RuleFor(v => v.DuplicatePartyId).NotEmpty();
            RuleFor(v => v.Status).NotNull();
            RuleFor(v => v.MatchScore).NotEmpty();
            RuleFor(v => v.Reason).MaximumLength(200);
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}

using FluentValidation;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Validator for DeleteMergeCandidateCommandValidator.
/// </summary>
public sealed class DeleteMergeCandidateCommandValidator : AbstractValidator<DeleteMergeCandidateCommand>
{
    public DeleteMergeCandidateCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
        }
}

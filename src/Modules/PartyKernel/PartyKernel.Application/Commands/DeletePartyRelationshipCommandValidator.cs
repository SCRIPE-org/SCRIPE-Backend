using FluentValidation;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Validator for DeletePartyRelationshipCommandValidator.
/// </summary>
public sealed class DeletePartyRelationshipCommandValidator : AbstractValidator<DeletePartyRelationshipCommand>
{
    public DeletePartyRelationshipCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
        }
}

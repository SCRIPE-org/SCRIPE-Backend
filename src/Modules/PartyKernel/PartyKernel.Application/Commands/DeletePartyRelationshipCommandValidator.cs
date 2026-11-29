using FluentValidation;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Validator for DeletePartyRelationshipCommand.
/// </summary>
public sealed class DeletePartyRelationshipCommandValidator
    : AbstractValidator<DeletePartyRelationshipCommand>
{
    public DeletePartyRelationshipCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
    }
}

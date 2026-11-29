using FluentValidation;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Validator for UpdatePartyRelationshipCommand.
/// </summary>
public sealed class UpdatePartyRelationshipCommandValidator
    : AbstractValidator<UpdatePartyRelationshipCommand>
{
    public UpdatePartyRelationshipCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
        RuleFor(v => v.SourcePartyId).NotEmpty();
        RuleFor(v => v.TargetPartyId).NotEmpty();
        RuleFor(v => v.RelationshipType).IsInEnum();
    }
}

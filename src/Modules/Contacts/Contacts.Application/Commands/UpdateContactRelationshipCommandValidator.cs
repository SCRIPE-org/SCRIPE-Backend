using FluentValidation;

namespace Contacts.Application.Commands;

/// <summary>
/// Validator for UpdatePartyRelationshipCommand.
/// </summary>
public sealed class UpdatePartyRelationshipCommandValidator
    : AbstractValidator<UpdatePartyRelationshipCommand>
{
    public UpdatePartyRelationshipCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
        RuleFor(v => v.SourceContactId).NotEmpty();
        RuleFor(v => v.TargetContactId).NotEmpty();
        RuleFor(v => v.RelationshipType).IsInEnum();
    }
}

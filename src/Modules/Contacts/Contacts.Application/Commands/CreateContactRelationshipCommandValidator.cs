using FluentValidation;

namespace Contacts.Application.Commands;

/// <summary>
/// Validator for CreatePartyRelationshipCommand.
/// </summary>
public sealed class CreatePartyRelationshipCommandValidator
    : AbstractValidator<CreatePartyRelationshipCommand>
{
    public CreatePartyRelationshipCommandValidator()
    {
        RuleFor(v => v.SourceContactId).NotEmpty();
        RuleFor(v => v.TargetContactId).NotEmpty();
        RuleFor(v => v.RelationshipType).IsInEnum();
    }
}

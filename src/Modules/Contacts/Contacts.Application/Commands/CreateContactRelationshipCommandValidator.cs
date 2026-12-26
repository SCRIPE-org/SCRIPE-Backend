using FluentValidation;

namespace Contacts.Application.Commands;

/// <summary>
/// Validator for CreatePartyRelationshipCommand.
/// </summary>
public sealed class CreateContactRelationshipCommandValidator
    : AbstractValidator<CreatePartyRelationshipCommand>
{
    public CreateContactRelationshipCommandValidator()
    {
        RuleFor(v => v.SourceContactId).NotEmpty();
        RuleFor(v => v.TargetContactId).NotEmpty();
        RuleFor(v => v.RelationshipType).IsInEnum();
    }
}

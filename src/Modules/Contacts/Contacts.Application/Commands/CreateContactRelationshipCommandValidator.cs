using FluentValidation;

namespace Contacts.Application.Commands;

/// <summary>
/// Validator for CreateContactRelationshipCommand.
/// </summary>
public sealed class CreateContactRelationshipCommandValidator
    : AbstractValidator<CreateContactRelationshipCommand>
{
    public CreateContactRelationshipCommandValidator()
    {
        RuleFor(v => v.SourceContactId).NotEmpty();
        RuleFor(v => v.TargetContactId).NotEmpty();
        RuleFor(v => v.RelationshipType).IsInEnum();
    }
}

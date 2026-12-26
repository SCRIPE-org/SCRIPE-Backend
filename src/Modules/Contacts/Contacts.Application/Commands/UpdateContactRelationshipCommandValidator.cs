using FluentValidation;

namespace Contacts.Application.Commands;

/// <summary>
/// Validator for UpdateContactRelationshipCommand.
/// </summary>
public sealed class UpdateContactRelationshipCommandValidator
    : AbstractValidator<UpdateContactRelationshipCommand>
{
    public UpdateContactRelationshipCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
        RuleFor(v => v.SourceContactId).NotEmpty();
        RuleFor(v => v.TargetContactId).NotEmpty();
        RuleFor(v => v.RelationshipType).IsInEnum();
    }
}

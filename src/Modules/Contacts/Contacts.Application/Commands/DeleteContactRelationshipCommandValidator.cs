using FluentValidation;

namespace Contacts.Application.Commands;

/// <summary>
/// Validator for DeletePartyRelationshipCommand.
/// </summary>
public sealed class DeleteContactRelationshipCommandValidator
    : AbstractValidator<DeletePartyRelationshipCommand>
{
    public DeleteContactRelationshipCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
    }
}

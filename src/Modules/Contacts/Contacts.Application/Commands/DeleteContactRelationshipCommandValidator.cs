using FluentValidation;

namespace Contacts.Application.Commands;

/// <summary>
/// Validator for DeleteContactRelationshipCommand.
/// </summary>
public sealed class DeleteContactRelationshipCommandValidator
    : AbstractValidator<DeleteContactRelationshipCommand>
{
    public DeleteContactRelationshipCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
    }
}

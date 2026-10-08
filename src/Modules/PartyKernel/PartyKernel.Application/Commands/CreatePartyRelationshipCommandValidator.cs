using FluentValidation;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Validator for CreatePartyRelationshipCommandValidator.
/// </summary>
public sealed class CreatePartyRelationshipCommandValidator : AbstractValidator<CreatePartyRelationshipCommand>
{
    public CreatePartyRelationshipCommandValidator()
    {
            RuleFor(v => v.SourcePartyId).NotEmpty();
            RuleFor(v => v.TargetPartyId).NotEmpty();
            RuleFor(v => v.RelationshipType).NotNull();
            RuleFor(v => v.ValidFrom).NotNull();
        }
}

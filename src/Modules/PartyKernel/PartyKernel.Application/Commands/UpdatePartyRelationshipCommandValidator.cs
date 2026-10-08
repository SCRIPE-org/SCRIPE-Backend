using FluentValidation;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Validator for UpdatePartyRelationshipCommandValidator.
/// </summary>
public sealed class UpdatePartyRelationshipCommandValidator : AbstractValidator<UpdatePartyRelationshipCommand>
{
    public UpdatePartyRelationshipCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
            RuleFor(v => v.SourcePartyId).NotEmpty();
            RuleFor(v => v.TargetPartyId).NotEmpty();
            RuleFor(v => v.RelationshipType).NotNull();
            RuleFor(v => v.ValidFrom).NotNull();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}

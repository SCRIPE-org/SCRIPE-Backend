using FluentValidation;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Validator for UpdateBusinessUnitCommandValidator.
/// </summary>
public sealed class UpdateBusinessUnitCommandValidator : AbstractValidator<UpdateBusinessUnitCommand>
{
    public UpdateBusinessUnitCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.LegalEntityId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.ParentBusinessUnitId).MaximumLength(200);
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}

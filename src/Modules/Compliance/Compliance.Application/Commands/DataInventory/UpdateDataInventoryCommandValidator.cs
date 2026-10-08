using FluentValidation;

namespace Compliance.Application.Commands.DataInventory;

/// <summary>
/// Validator for UpdateDataInventoryCommandValidator.
/// </summary>
public sealed class UpdateDataInventoryCommandValidator : AbstractValidator<UpdateDataInventoryCommand>
{
    public UpdateDataInventoryCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.ModuleName).NotEmpty().MaximumLength(200);
            RuleFor(v => v.EntityName).NotEmpty().MaximumLength(200);
            RuleFor(v => v.FieldName).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Category).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(200);
            RuleFor(v => v.IsErasable).NotNull();
            RuleFor(v => v.IsExportable).NotNull();
            RuleFor(v => v.LegalBasis).NotEmpty().MaximumLength(200);
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}

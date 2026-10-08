using FluentValidation;

namespace Compliance.Application.Commands.DataInventory;

/// <summary>
/// Validator for CreateDataInventoryCommand.
/// </summary>
public sealed class CreateDataInventoryCommandValidator : AbstractValidator<CreateDataInventoryCommand>
{
    public CreateDataInventoryCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.ModuleName).NotEmpty().MaximumLength(200);
            RuleFor(v => v.EntityName).NotEmpty().MaximumLength(200);
            RuleFor(v => v.FieldName).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Category).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(2000).When(v => v.Description != null);
            RuleFor(v => v.LegalBasis).NotEmpty().MaximumLength(200);
    }
}

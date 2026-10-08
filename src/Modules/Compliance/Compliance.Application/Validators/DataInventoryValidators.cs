using Compliance.Application.Commands.Consent;
using Compliance.Application.Commands.DataInventory;
using Compliance.Application.Commands.Dsr;
using Compliance.Application.Commands.Regulations;
using Compliance.Application.Commands.Reports;
using Compliance.Application.Commands.Retention;
using FluentValidation;

namespace Compliance.Application.Validators;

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

/// <summary>
/// Validator for UpdateDataInventoryCommand.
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
            RuleFor(v => v.Description).MaximumLength(2000).When(v => v.Description != null);
            RuleFor(v => v.LegalBasis).NotEmpty().MaximumLength(200);
    }
}

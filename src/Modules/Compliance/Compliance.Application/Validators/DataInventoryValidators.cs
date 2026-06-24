using Compliance.Application.Commands.Consent;
using Compliance.Application.Commands.DataInventory;
using Compliance.Application.Commands.Dsr;
using Compliance.Application.Commands.Regulations;
using Compliance.Application.Commands.Reports;
using Compliance.Application.Commands.Retention;
using FluentValidation;

namespace Compliance.Application.Validators;

/// <summary>
/// Defines utility methods and parameters for the Create Data Inventory Command Validator component within the identity, billing, or system layers.
/// </summary>
public class CreateDataInventoryCommandValidator : AbstractValidator<CreateDataInventoryCommand>
{
    private static readonly string[] ValidDataCategories =
        ["Personal", "Sensitive", "Financial", "Health", "Behavioral", "Technical", "Legal"];

    private static readonly string[] ValidLegalBases =
        ["Consent", "Contract", "LegalObligation", "VitalInterests", "PublicTask", "LegitimateInterests"];

    public CreateDataInventoryCommandValidator()
    {
        RuleFor(x => x.ModuleName)
            .NotEmpty().WithMessage("Module name is required.")
            .MaximumLength(100).WithMessage("Module name must not exceed 100 characters.");

        RuleFor(x => x.EntityName)
            .NotEmpty().WithMessage("Entity name is required.")
            .MaximumLength(100).WithMessage("Entity name must not exceed 100 characters.");

        RuleFor(x => x.FieldName)
            .NotEmpty().WithMessage("Field name is required.")
            .MaximumLength(100).WithMessage("Field name must not exceed 100 characters.");

        RuleFor(x => x.Category)
            .NotEmpty().WithMessage("Data category is required.")
            .Must(c => ValidDataCategories.Contains(c))
            .WithMessage($"Data category must be one of: {string.Join(", ", ValidDataCategories)}.");

        RuleFor(x => x.LegalBasis)
            .NotEmpty().WithMessage("Legal basis is required.")
            .Must(lb => ValidLegalBases.Contains(lb))
            .WithMessage($"Legal basis must be one of: {string.Join(", ", ValidLegalBases)}.");

        RuleFor(x => x.Description)
            .MaximumLength(1000).When(x => x.Description is not null)
            .WithMessage("Description must not exceed 1000 characters.");
    }
}

/// <summary>
/// Defines utility methods and parameters for the Update Data Inventory Command Validator component within the identity, billing, or system layers.
/// </summary>
public class UpdateDataInventoryCommandValidator : AbstractValidator<UpdateDataInventoryCommand>
{
    private static readonly string[] ValidDataCategories =
        ["Personal", "Sensitive", "Financial", "Health", "Behavioral", "Technical", "Legal"];

    private static readonly string[] ValidLegalBases =
        ["Consent", "Contract", "LegalObligation", "VitalInterests", "PublicTask", "LegitimateInterests"];

    public UpdateDataInventoryCommandValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty().WithMessage("Data inventory item ID is required.");

        RuleFor(x => x.ModuleName)
            .NotEmpty().WithMessage("Module name is required.")
            .MaximumLength(100).WithMessage("Module name must not exceed 100 characters.");

        RuleFor(x => x.EntityName)
            .NotEmpty().WithMessage("Entity name is required.")
            .MaximumLength(100).WithMessage("Entity name must not exceed 100 characters.");

        RuleFor(x => x.FieldName)
            .NotEmpty().WithMessage("Field name is required.")
            .MaximumLength(100).WithMessage("Field name must not exceed 100 characters.");

        RuleFor(x => x.Category)
            .NotEmpty().WithMessage("Data category is required.")
            .Must(c => ValidDataCategories.Contains(c))
            .WithMessage($"Data category must be one of: {string.Join(", ", ValidDataCategories)}.");

        RuleFor(x => x.LegalBasis)
            .NotEmpty().WithMessage("Legal basis is required.")
            .Must(lb => ValidLegalBases.Contains(lb))
            .WithMessage($"Legal basis must be one of: {string.Join(", ", ValidLegalBases)}.");
    }
}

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
        ["Contact", "Profile", "Financial", "Security", "Organisation", "Content"];

    private static readonly string[] ValidLegalBases =
        ["Consent", "Contract", "LegalObligation", "VitalInterests", "PublicTask", "LegitimateInterests"];

    public CreateDataInventoryCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.ModuleName).NotEmpty().MaximumLength(200);
            RuleFor(v => v.EntityName).NotEmpty().MaximumLength(200);
            RuleFor(v => v.FieldName).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Category).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(200);
            RuleFor(v => v.IsErasable).NotNull();
            RuleFor(v => v.IsExportable).NotNull();
            RuleFor(v => v.LegalBasis).NotEmpty().MaximumLength(200);
        }.");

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
        ["Contact", "Profile", "Financial", "Security", "Organisation", "Content"];

    private static readonly string[] ValidLegalBases =
        ["Consent", "Contract", "LegalObligation", "VitalInterests", "PublicTask", "LegitimateInterests"];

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
        }.");

        RuleFor(x => x.LegalBasis)
            .NotEmpty().WithMessage("Legal basis is required.")
            .Must(lb => ValidLegalBases.Contains(lb))
            .WithMessage($"Legal basis must be one of: {string.Join(", ", ValidLegalBases)}.");
    }
}

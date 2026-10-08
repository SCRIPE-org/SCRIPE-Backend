using Compliance.Application.Commands.Consent;
using Compliance.Application.Commands.DataInventory;
using Compliance.Application.Commands.Dsr;
using Compliance.Application.Commands.Regulations;
using Compliance.Application.Commands.Reports;
using Compliance.Application.Commands.Retention;
using FluentValidation;

namespace Compliance.Application.Validators;

/// <summary>
/// Defines utility methods and parameters for the Create Regulation Command Validator component within the identity, billing, or system layers.
/// </summary>
public class CreateRegulationCommandValidator : AbstractValidator<CreateRegulationCommand>
{
    public CreateRegulationCommandValidator()
    {
            RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Jurisdiction).MaximumLength(200);
            RuleFor(v => v.DsrDeadlineDays).NotEmpty();
            RuleFor(v => v.DefaultRetentionJson).MaximumLength(200);
            RuleFor(v => v.ReferenceUrl).MaximumLength(200);
            RuleFor(v => v.IsActive).NotNull();
        }
}

/// <summary>
/// Defines utility methods and parameters for the Update Regulation Command Validator component within the identity, billing, or system layers.
/// </summary>
public class UpdateRegulationCommandValidator : AbstractValidator<UpdateRegulationCommand>
{
    public UpdateRegulationCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Jurisdiction).MaximumLength(200);
            RuleFor(v => v.DsrDeadlineDays).NotEmpty();
            RuleFor(v => v.DefaultRetentionJson).MaximumLength(200);
            RuleFor(v => v.ReferenceUrl).MaximumLength(200);
            RuleFor(v => v.IsActive).NotNull();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}

/// <summary>
/// Defines utility methods and parameters for the Add Consent Purpose Command Validator component within the identity, billing, or system layers.
/// </summary>
public class AddConsentPurposeCommandValidator : AbstractValidator<AddConsentPurposeCommand>
{
    public AddConsentPurposeCommandValidator()
    {
            RuleFor(v => v.RegulationProfileId).NotEmpty();
            RuleFor(v => v.Key).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(200);
            RuleFor(v => v.LegalBasis).NotEmpty().MaximumLength(200);
            RuleFor(v => v.IsRequired).NotNull();
            RuleFor(v => v.SortOrder).NotEmpty();
        }
}

/// <summary>
/// Defines utility methods and parameters for the Update Consent Purpose Command Validator component within the identity, billing, or system layers.
/// </summary>
public class UpdateConsentPurposeCommandValidator : AbstractValidator<UpdateConsentPurposeCommand>
{
    public UpdateConsentPurposeCommandValidator()
    {
            RuleFor(v => v.PurposeId).NotEmpty();
            RuleFor(v => v.Key).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(200);
            RuleFor(v => v.LegalBasis).NotEmpty().MaximumLength(200);
            RuleFor(v => v.IsRequired).NotNull();
            RuleFor(v => v.SortOrder).NotEmpty();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}

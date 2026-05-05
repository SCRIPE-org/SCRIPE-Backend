using Compliance.Application.Commands.Consent;
using Compliance.Application.Commands.DataInventory;
using Compliance.Application.Commands.Dsr;
using Compliance.Application.Commands.Regulations;
using Compliance.Application.Commands.Reports;
using Compliance.Application.Commands.Retention;
using FluentValidation;

namespace Compliance.Application.Validators;

// ─────────────────────────────────────────────────────────────────────────────
//  Regulation Validators
// ─────────────────────────────────────────────────────────────────────────────

public class CreateRegulationCommandValidator : AbstractValidator<CreateRegulationCommand>
{
    public CreateRegulationCommandValidator()
    {
        RuleFor(x => x.Code)
            .NotEmpty().WithMessage("Regulation code is required.")
            .MaximumLength(50).WithMessage("Regulation code must not exceed 50 characters.")
            .Matches(@"^[A-Z0-9_\-]+$").WithMessage("Regulation code must only contain uppercase letters, digits, hyphens, and underscores.");

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Regulation name is required.")
            .MaximumLength(200).WithMessage("Regulation name must not exceed 200 characters.");

        RuleFor(x => x.DsrDeadlineDays)
            .GreaterThan(0).WithMessage("DSR deadline days must be a positive number.")
            .LessThanOrEqualTo(365).WithMessage("DSR deadline days cannot exceed 365 days.");

        RuleFor(x => x.ReferenceUrl)
            .MaximumLength(500).When(x => x.ReferenceUrl is not null)
            .WithMessage("Reference URL must not exceed 500 characters.");
    }
}

public class UpdateRegulationCommandValidator : AbstractValidator<UpdateRegulationCommand>
{
    public UpdateRegulationCommandValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty().WithMessage("Regulation ID is required.");

        RuleFor(x => x.Code)
            .NotEmpty().WithMessage("Regulation code is required.")
            .MaximumLength(50).WithMessage("Regulation code must not exceed 50 characters.")
            .Matches(@"^[A-Z0-9_\-]+$").WithMessage("Regulation code must only contain uppercase letters, digits, hyphens, and underscores.");

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Regulation name is required.")
            .MaximumLength(200).WithMessage("Regulation name must not exceed 200 characters.");

        RuleFor(x => x.DsrDeadlineDays)
            .GreaterThan(0).WithMessage("DSR deadline days must be a positive number.")
            .LessThanOrEqualTo(365).WithMessage("DSR deadline days cannot exceed 365 days.");
    }
}

public class AddConsentPurposeCommandValidator : AbstractValidator<AddConsentPurposeCommand>
{
    public AddConsentPurposeCommandValidator()
    {
        RuleFor(x => x.RegulationProfileId)
            .NotEmpty().WithMessage("Regulation profile ID is required.");

        RuleFor(x => x.Key)
            .NotEmpty().WithMessage("Purpose key is required.")
            .MaximumLength(100).WithMessage("Purpose key must not exceed 100 characters.")
            .Matches(@"^[a-z0-9_\.\-]+$").WithMessage("Purpose key must use lowercase letters, digits, underscores, dots or hyphens.");

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Purpose name is required.")
            .MaximumLength(200).WithMessage("Purpose name must not exceed 200 characters.");

        RuleFor(x => x.LegalBasis)
            .NotEmpty().WithMessage("Legal basis is required.")
            .MaximumLength(100).WithMessage("Legal basis must not exceed 100 characters.");

        RuleFor(x => x.SortOrder)
            .GreaterThanOrEqualTo(0).WithMessage("Sort order cannot be negative.");
    }
}

public class UpdateConsentPurposeCommandValidator : AbstractValidator<UpdateConsentPurposeCommand>
{
    public UpdateConsentPurposeCommandValidator()
    {
        RuleFor(x => x.PurposeId)
            .NotEmpty().WithMessage("Purpose ID is required.");

        RuleFor(x => x.Key)
            .NotEmpty().WithMessage("Purpose key is required.")
            .MaximumLength(100).WithMessage("Purpose key must not exceed 100 characters.");

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Purpose name is required.")
            .MaximumLength(200).WithMessage("Purpose name must not exceed 200 characters.");

        RuleFor(x => x.LegalBasis)
            .NotEmpty().WithMessage("Legal basis is required.")
            .MaximumLength(100).WithMessage("Legal basis must not exceed 100 characters.");
    }
}

// ─────────────────────────────────────────────────────────────────────────────
//  Consent Validators
// ─────────────────────────────────────────────────────────────────────────────

public class RecordConsentCommandValidator : AbstractValidator<RecordConsentCommand>
{
    public RecordConsentCommandValidator()
    {
        RuleFor(x => x.TenantId)
            .NotEmpty().WithMessage("Tenant ID is required.");

        RuleFor(x => x.SubjectId)
            .NotEmpty().WithMessage("Subject ID is required.");

        RuleFor(x => x.PurposeId)
            .NotEmpty().WithMessage("Purpose ID is required.");

        RuleFor(x => x.Action)
            .IsInEnum().WithMessage("Invalid consent action. Must be Granted or Withdrawn.");

        RuleFor(x => x.ConsentVersion)
            .NotEmpty().WithMessage("Consent version is required.")
            .MaximumLength(50).WithMessage("Consent version must not exceed 50 characters.");

        RuleFor(x => x.CollectionMethod)
            .NotEmpty().WithMessage("Collection method is required.")
            .MaximumLength(100).WithMessage("Collection method must not exceed 100 characters.");
    }
}

// ─────────────────────────────────────────────────────────────────────────────
//  DSR Validators
// ─────────────────────────────────────────────────────────────────────────────

public class SubmitDsrCommandValidator : AbstractValidator<SubmitDsrCommand>
{
    public SubmitDsrCommandValidator()
    {
        RuleFor(x => x.TenantId)
            .NotEmpty().WithMessage("Tenant ID is required.");

        RuleFor(x => x.SubjectId)
            .NotEmpty().WithMessage("Subject ID is required.");

        RuleFor(x => x.SubjectEmail)
            .NotEmpty().WithMessage("Subject email is required.")
            .EmailAddress().WithMessage("Subject email must be a valid email address.")
            .MaximumLength(320).WithMessage("Subject email must not exceed 320 characters.");

        RuleFor(x => x.RequestType)
            .IsInEnum().WithMessage("Invalid DSR request type.");

        RuleFor(x => x.RegulationCode)
            .NotEmpty().WithMessage("Regulation code is required.")
            .MaximumLength(50).WithMessage("Regulation code must not exceed 50 characters.");

        RuleFor(x => x.RequesterNotes)
            .MaximumLength(2000).When(x => x.RequesterNotes is not null)
            .WithMessage("Requester notes must not exceed 2000 characters.");
    }
}

public class ReviewDsrCommandValidator : AbstractValidator<ReviewDsrCommand>
{
    public ReviewDsrCommandValidator()
    {
        RuleFor(x => x.DsrId)
            .NotEmpty().WithMessage("DSR ID is required.");

        // Correct property name: ReviewingAdminId (not ReviewedByAdminId)
        RuleFor(x => x.ReviewingAdminId)
            .NotEmpty().WithMessage("Reviewing admin ID is required.");

        RuleFor(x => x.Resolution)
            .MaximumLength(2000).When(x => x.Resolution is not null)
            .WithMessage("Resolution notes must not exceed 2000 characters.");
    }
}

public class CancelDsrCommandValidator : AbstractValidator<CancelDsrCommand>
{
    public CancelDsrCommandValidator()
    {
        RuleFor(x => x.DsrId)
            .NotEmpty().WithMessage("DSR ID is required.");

        RuleFor(x => x.CancelledByAdminId)
            .NotEmpty().WithMessage("Cancelling admin ID is required.");

        RuleFor(x => x.Reason)
            .MaximumLength(1000).When(x => x.Reason is not null)
            .WithMessage("Cancellation reason must not exceed 1000 characters.");
    }
}

public class ConfirmErasureCommandValidator : AbstractValidator<ConfirmErasureCommand>
{
    public ConfirmErasureCommandValidator()
    {
        RuleFor(x => x.DsrId)
            .NotEmpty().WithMessage("DSR ID is required.");

        RuleFor(x => x.AdminId)
            .NotEmpty().WithMessage("Admin ID is required for erasure confirmation.");
    }
}

// ─────────────────────────────────────────────────────────────────────────────
//  Retention Policy Validators
// ─────────────────────────────────────────────────────────────────────────────

public class CreateRetentionPolicyCommandValidator : AbstractValidator<CreateRetentionPolicyCommand>
{
    public CreateRetentionPolicyCommandValidator()
    {
        RuleFor(x => x.TenantId)
            .NotEmpty().WithMessage("Tenant ID is required.");

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Policy name is required.")
            .MaximumLength(200).WithMessage("Policy name must not exceed 200 characters.");

        RuleFor(x => x.Category)
            .NotEmpty().WithMessage("Data category is required.")
            .MaximumLength(100).WithMessage("Data category must not exceed 100 characters.");

        RuleFor(x => x.RetentionDays)
            .GreaterThan(0).WithMessage("Retention days must be a positive number.")
            .LessThanOrEqualTo(36500).WithMessage("Retention period cannot exceed 100 years (36500 days).");

        RuleFor(x => x.ExpiryAction)
            .NotEmpty().WithMessage("Expiry action is required.")
            .MaximumLength(50).WithMessage("Expiry action must not exceed 50 characters.");
    }
}

public class UpdateRetentionPolicyCommandValidator : AbstractValidator<UpdateRetentionPolicyCommand>
{
    public UpdateRetentionPolicyCommandValidator()
    {
        RuleFor(x => x.TenantId)
            .NotEmpty().WithMessage("Tenant ID is required.");

        RuleFor(x => x.PolicyId)
            .NotEmpty().WithMessage("Policy ID is required.");

        RuleFor(x => x.RetentionDays)
            .GreaterThan(0).WithMessage("Retention days must be a positive number.")
            .LessThanOrEqualTo(36500).WithMessage("Retention period cannot exceed 100 years (36500 days).");

        RuleFor(x => x.ExpiryAction)
            .NotEmpty().WithMessage("Expiry action is required.")
            .MaximumLength(50).WithMessage("Expiry action must not exceed 50 characters.");
    }
}

// ─────────────────────────────────────────────────────────────────────────────
//  Data Inventory Validators
// ─────────────────────────────────────────────────────────────────────────────

public class CreateDataInventoryCommandValidator : AbstractValidator<CreateDataInventoryCommand>
{
    private static readonly string[] ValidDataCategories =
        ["Personal", "Sensitive", "Financial", "Health", "Behavioral", "Technical", "Legal"];

    private static readonly string[] ValidSensitivityLevels =
        ["Low", "Medium", "High", "Critical"];

    private static readonly string[] ValidLegalBases =
        ["Consent", "Contract", "LegalObligation", "VitalInterests", "PublicTask", "LegitimateInterests"];

    public CreateDataInventoryCommandValidator()
    {
        RuleFor(x => x.TenantId)
            .NotEmpty().WithMessage("Tenant ID is required.");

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

        RuleFor(x => x.Sensitivity)
            .NotEmpty().WithMessage("Sensitivity level is required.")
            .Must(s => ValidSensitivityLevels.Contains(s))
            .WithMessage($"Sensitivity must be one of: {string.Join(", ", ValidSensitivityLevels)}.");

        RuleFor(x => x.LegalBasis)
            .NotEmpty().WithMessage("Legal basis is required.")
            .Must(lb => ValidLegalBases.Contains(lb))
            .WithMessage($"Legal basis must be one of: {string.Join(", ", ValidLegalBases)}.");

        RuleFor(x => x.Description)
            .MaximumLength(1000).When(x => x.Description is not null)
            .WithMessage("Description must not exceed 1000 characters.");
    }
}

public class UpdateDataInventoryCommandValidator : AbstractValidator<UpdateDataInventoryCommand>
{
    private static readonly string[] ValidDataCategories =
        ["Personal", "Sensitive", "Financial", "Health", "Behavioral", "Technical", "Legal"];

    private static readonly string[] ValidSensitivityLevels =
        ["Low", "Medium", "High", "Critical"];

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

        RuleFor(x => x.Sensitivity)
            .NotEmpty().WithMessage("Sensitivity level is required.")
            .Must(s => ValidSensitivityLevels.Contains(s))
            .WithMessage($"Sensitivity must be one of: {string.Join(", ", ValidSensitivityLevels)}.");

        RuleFor(x => x.LegalBasis)
            .NotEmpty().WithMessage("Legal basis is required.")
            .Must(lb => ValidLegalBases.Contains(lb))
            .WithMessage($"Legal basis must be one of: {string.Join(", ", ValidLegalBases)}.");
    }
}

// ─────────────────────────────────────────────────────────────────────────────
//  Reports Validators
// ─────────────────────────────────────────────────────────────────────────────

public class GenerateComplianceReportCommandValidator : AbstractValidator<GenerateComplianceReportCommand>
{
    public GenerateComplianceReportCommandValidator()
    {
        RuleFor(x => x.TenantId)
            .NotEmpty().WithMessage("Tenant ID is required.");

        RuleFor(x => x.ReportType)
            .NotEmpty().WithMessage("Report type is required.")
            .MaximumLength(100).WithMessage("Report type must not exceed 100 characters.");

        // PeriodStart < PeriodEnd — only validate when both are provided
        RuleFor(x => x.PeriodStart)
            .LessThanOrEqualTo(x => x.PeriodEnd)
            .When(x => x.PeriodStart.HasValue && x.PeriodEnd.HasValue)
            .WithMessage("Period start date must be before or equal to period end date.");

        RuleFor(x => x.PeriodEnd)
            .LessThanOrEqualTo(DateTime.UtcNow)
            .When(x => x.PeriodEnd.HasValue)
            .WithMessage("Period end date cannot be in the future.");
    }
}

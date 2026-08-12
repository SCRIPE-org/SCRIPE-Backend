using Compliance.Application.Commands.Consent;
using Compliance.Application.Commands.DataInventory;
using Compliance.Application.Commands.Dsr;
using Compliance.Application.Commands.Regulations;
using Compliance.Application.Commands.Reports;
using Compliance.Application.Commands.Retention;
using FluentValidation;

namespace Compliance.Application.Validators;

/// <summary>
/// Defines utility methods and parameters for the Generate Compliance Report Command Validator component within the identity, billing, or system layers.
/// </summary>
public class GenerateComplianceReportCommandValidator : AbstractValidator<GenerateComplianceReportCommand>
{
    public GenerateComplianceReportCommandValidator()
    {
        // TenantId is intentionally unvalidated here: null is a legitimate request for a
        // platform-level/global report (ComplianceReport.TenantId), reachable only by a genuine
        // platform-level caller since the feature-check pipeline behavior rejects any other
        // no-tenant caller upstream. A NotEmpty() rule on this nullable field would reject that
        // null before the handler's Pattern-B quota skip ever runs, re-breaking the fix. The
        // field is never client-supplied (the controller derives it from the authenticated
        // context), so there is no untrusted input to validate here.

        RuleFor(x => x.ReportType)
            .NotEmpty().WithMessage("Report type is required.")
            .MaximumLength(100).WithMessage("Report type must not exceed 100 characters.");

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

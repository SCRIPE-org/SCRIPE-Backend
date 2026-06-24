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
        RuleFor(x => x.TenantId)
            .NotEmpty().WithMessage("Tenant ID is required.");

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

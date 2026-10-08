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
            RuleFor(v => v.ReportType).NotEmpty().MaximumLength(200);
            RuleFor(v => v.RegulationCode).MaximumLength(200);
        }
}

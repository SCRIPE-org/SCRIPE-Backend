using FluentValidation;

namespace Compliance.Application.Commands.Reports;

/// <summary>
/// Validator for GenerateComplianceReportCommand.
/// </summary>
public sealed class GenerateComplianceReportCommandValidator : AbstractValidator<GenerateComplianceReportCommand>
{
    public GenerateComplianceReportCommandValidator()
    {
            RuleFor(v => v.ReportType).NotEmpty().MaximumLength(200);
            RuleFor(v => v.RegulationCode).MaximumLength(200).When(v => v.RegulationCode != null);
    }
}

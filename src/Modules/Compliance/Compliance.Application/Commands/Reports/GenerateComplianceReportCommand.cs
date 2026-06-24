namespace Compliance.Application.Commands.Reports;

/// <summary>
/// Command to generate compliance report.
/// </summary>
public sealed record GenerateComplianceReportCommand(
    Guid TenantId,
    string ReportType,
    string? RegulationCode,
    DateTime? PeriodStart,
    DateTime? PeriodEnd
) : ICommand<string>;

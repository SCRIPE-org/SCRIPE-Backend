namespace Compliance.Application.Commands.Reports;

public sealed record GenerateComplianceReportCommand(
    Guid TenantId,
    string ReportType,
    string? RegulationCode,
    DateTime? PeriodStart,
    DateTime? PeriodEnd
) : ICommand<string>;

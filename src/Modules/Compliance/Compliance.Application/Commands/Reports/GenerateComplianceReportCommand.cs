namespace Compliance.Application.Commands.Reports;

public record GenerateComplianceReportCommand(
    Guid TenantId,
    string ReportType,
    string? RegulationCode,
    DateTime? PeriodStart,
    DateTime? PeriodEnd
) : IRequest<Result<string>>;

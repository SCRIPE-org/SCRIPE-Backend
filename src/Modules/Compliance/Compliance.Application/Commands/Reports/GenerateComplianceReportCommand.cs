using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Commands.Reports;

/// <summary>
/// Command payload record used to execute state changes for generate compliance report command.
/// Contains fields such as TenantId, ReportType, RegulationCode.
/// </summary>
public sealed record GenerateComplianceReportCommand(
    Guid TenantId,
    string ReportType,
    string? RegulationCode,
    DateTime? PeriodStart,
    DateTime? PeriodEnd
) : ICommand<string>, IRequireFeature
{
    public string RequiredFeatureName => "Compliance.Enabled";
}

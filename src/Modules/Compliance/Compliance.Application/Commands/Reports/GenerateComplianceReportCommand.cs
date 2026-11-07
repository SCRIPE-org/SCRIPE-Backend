using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Compliance.Application.Commands.Reports;

/// <summary>
/// Command payload record used to execute state changes for generate compliance report command.
/// Contains fields such as TenantId, ReportType, RegulationCode.
/// </summary>
/// <param name="TenantId">
/// Null generates a platform-level/global report (see <see cref="Compliance.Domain.Entities.ComplianceReport.TenantId"/>).
/// Only reachable by a genuine platform-level caller, since the feature-check pipeline behavior
/// rejects any other no-tenant caller before this handler runs. Otherwise the requesting tenant.
/// </param>
/// <summary>
/// Represents the GenerateComplianceReportCommand type.
/// </summary>
public sealed record GenerateComplianceReportCommand(
    Guid? TenantId,
    string ReportType,
    string? RegulationCode,
    DateTime? PeriodStart,
    DateTime? PeriodEnd
) : ICommand<string>, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Compliance.Enabled";
}

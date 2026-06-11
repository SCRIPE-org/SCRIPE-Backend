using Entitlements.Application.Queries.Analytics.GenerateAnalyticsReport;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries.Analytics.GenerateAnalyticsReport;

/// <summary>
/// Generate on-demand analytics PDF report.
/// Returns file bytes with all analytics sections.
/// </summary>
public sealed record GenerateAnalyticsReportCommand(
    DateTime? From,
    DateTime? To,
    Guid? TenantId,
    string Currency
) : IQuery<Result<byte[]>>;

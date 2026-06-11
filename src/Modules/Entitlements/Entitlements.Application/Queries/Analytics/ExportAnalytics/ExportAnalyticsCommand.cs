using Entitlements.Application.Queries.Analytics.ExportAnalytics;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries.Analytics.ExportAnalytics;

/// <summary>
/// Export analytics data in requested format (CSV, XLSX, PDF).
/// Returns file bytes.
/// </summary>
public sealed record ExportAnalyticsCommand(
    string Format,
    DateTime? From,
    DateTime? To,
    Guid? TenantId,
    bool IncludeMrrMovement,
    bool IncludeCohort,
    bool IncludeHealth,
    bool IncludeForecast
) : IQuery<Result<byte[]>>;

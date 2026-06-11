using Entitlements.Application.Queries.Analytics.GetReportPreference;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries.Analytics.GetReportPreference;

/// <summary>
/// Get admin's report preference.
/// </summary>
public sealed record GetReportPreferenceQuery() : IQuery<Result<ReportPreferenceResponse>>;

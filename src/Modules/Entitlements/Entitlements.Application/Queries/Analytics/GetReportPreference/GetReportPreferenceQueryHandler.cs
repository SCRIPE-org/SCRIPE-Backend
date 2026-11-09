using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Analytics.GetReportPreference;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Analytics.GetReportPreference;

/// <summary>
/// Handler for GetReportPreferenceQuery — get the current admin's report preference.
/// </summary>
public sealed class GetReportPreferenceQueryHandler
    : IRequestHandler<GetReportPreferenceQuery, Result<ReportPreferenceResponse>>
{
    private readonly IAnalyticsReportPreferenceRepository _prefRepo;
    private readonly ICurrentUser _currentUser;

    public GetReportPreferenceQueryHandler(
        IAnalyticsReportPreferenceRepository prefRepo,
        ICurrentUser currentUser
    )
    {
        _prefRepo = prefRepo;
        _currentUser = currentUser;
    }

    public async Task<Result<ReportPreferenceResponse>> Handle(
        GetReportPreferenceQuery request,
        CancellationToken ct
    )
    {
        var adminId = _currentUser.Id ?? Guid.Empty;
        var pref = await _prefRepo.GetByAdminIdAsync(adminId, ct);

        if (pref == null)
        {
            // Return defaults
            return Result.Success<ReportPreferenceResponse>(
                new ReportPreferenceResponse
                {
                    Cadence = "None",
                    Email = _currentUser.Username ?? string.Empty,
                    IncludeTenantBreakdown = true,
                    IncludeCohortAnalysis = true,
                    IncludeHealthScores = true,
                    IncludeForecasting = true,
                    Currency = "USD",
                    LastSentAt = null,
                }
            );
        }

        return Result.Success<ReportPreferenceResponse>(
            new ReportPreferenceResponse
            {
                Cadence = pref.Cadence.ToString(),
                Email = string.IsNullOrEmpty(pref.Email)
                    ? (_currentUser.Username ?? string.Empty)
                    : pref.Email,
                IncludeTenantBreakdown = pref.IncludeTenantBreakdown,
                IncludeCohortAnalysis = pref.IncludeCohortAnalysis,
                IncludeHealthScores = pref.IncludeHealthScores,
                IncludeForecasting = pref.IncludeForecasting,
                Currency = pref.Currency,
                LastSentAt = pref.LastSentAt,
            }
        );
    }
}

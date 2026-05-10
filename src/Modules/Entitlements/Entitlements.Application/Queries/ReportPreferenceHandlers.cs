using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries;

/// <summary>
/// Handler for GetReportPreferenceQuery — get the current admin's report preference.
/// </summary>
public sealed class GetReportPreferenceQueryHandler
    : IQueryHandler<GetReportPreferenceQuery, ReportPreferenceResponse>
{
    private readonly IAnalyticsReportPreferenceRepository _prefRepo;
    private readonly ICurrentUser _currentUser;

    public GetReportPreferenceQueryHandler(
        IAnalyticsReportPreferenceRepository prefRepo,
        ICurrentUser currentUser)
    {
        _prefRepo = prefRepo;
        _currentUser = currentUser;
    }

    public async Task<Result<ReportPreferenceResponse>> Handle(
        GetReportPreferenceQuery request, CancellationToken ct)
    {
        var adminId = _currentUser.Id ?? Guid.Empty;
        var pref = await _prefRepo.GetByAdminIdAsync(adminId, ct);

        if (pref == null)
        {
            // Return defaults
            return Result.Success<ReportPreferenceResponse>(new ReportPreferenceResponse
            {
                Cadence = "None",
                Email = _currentUser.Username ?? string.Empty,
                IncludeTenantBreakdown = true,
                IncludeCohortAnalysis = true,
                IncludeHealthScores = true,
                IncludeForecasting = true,
                Currency = "USD",
                LastSentAt = null,
            });
        }

        return Result.Success<ReportPreferenceResponse>(new ReportPreferenceResponse
        {
            Cadence = pref.Cadence.ToString(),
            Email = string.IsNullOrEmpty(pref.Email) ? (_currentUser.Username ?? string.Empty) : pref.Email,
            IncludeTenantBreakdown = pref.IncludeTenantBreakdown,
            IncludeCohortAnalysis = pref.IncludeCohortAnalysis,
            IncludeHealthScores = pref.IncludeHealthScores,
            IncludeForecasting = pref.IncludeForecasting,
            Currency = pref.Currency,
            LastSentAt = pref.LastSentAt,
        });
    }
}

/// <summary>
/// Handler for UpdateReportPreferenceCommand — upsert admin's report preference.
/// </summary>
public sealed class UpdateReportPreferenceCommandHandler
    : ICommandHandler<UpdateReportPreferenceCommand, ReportPreferenceResponse>
{
    private readonly IAnalyticsReportPreferenceRepository _prefRepo;
    private readonly ICurrentUser _currentUser;
    private readonly Entitlements.Application.Abstractions.IEntitlementsUnitOfWork _unitOfWork;

    public UpdateReportPreferenceCommandHandler(
        IAnalyticsReportPreferenceRepository prefRepo,
        ICurrentUser currentUser,
        Entitlements.Application.Abstractions.IEntitlementsUnitOfWork unitOfWork)
    {
        _prefRepo = prefRepo;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<ReportPreferenceResponse>> Handle(
        UpdateReportPreferenceCommand request, CancellationToken ct)
    {
        var adminId = _currentUser.Id ?? Guid.Empty;

        if (!Enum.TryParse<ReportCadence>(request.Cadence, true, out var cadence))
            return Result.Failure<ReportPreferenceResponse>(
                Error.Validation("Invalid cadence value. Use: None, Daily, Weekly, Monthly."));

        // Try to load existing preference
        var pref = await _prefRepo.GetByAdminIdAsync(adminId, ct);

        if (pref == null)
        {
            pref = new AnalyticsReportPreference
            {
                AdminId = adminId,
                Cadence = cadence,
                Email = request.Email ?? string.Empty,
                IncludeTenantBreakdown = request.IncludeTenantBreakdown,
                IncludeCohortAnalysis = request.IncludeCohortAnalysis,
                IncludeHealthScores = request.IncludeHealthScores,
                IncludeForecasting = request.IncludeForecasting,
                Currency = request.Currency,
            };
            await _prefRepo.AddAsync(pref, ct);
        }
        else
        {
            pref.Cadence = cadence;
            pref.Email = request.Email ?? string.Empty;
            pref.IncludeTenantBreakdown = request.IncludeTenantBreakdown;
            pref.IncludeCohortAnalysis = request.IncludeCohortAnalysis;
            pref.IncludeHealthScores = request.IncludeHealthScores;
            pref.IncludeForecasting = request.IncludeForecasting;
            pref.Currency = request.Currency;
            await _prefRepo.UpdateAsync(pref, ct);
        }

        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success<ReportPreferenceResponse>(new ReportPreferenceResponse
        {
            Cadence = pref.Cadence.ToString(),
            Email = string.IsNullOrEmpty(pref.Email) ? (_currentUser.Username ?? string.Empty) : pref.Email,
            IncludeTenantBreakdown = pref.IncludeTenantBreakdown,
            IncludeCohortAnalysis = pref.IncludeCohortAnalysis,
            IncludeHealthScores = pref.IncludeHealthScores,
            IncludeForecasting = pref.IncludeForecasting,
            Currency = pref.Currency,
            LastSentAt = pref.LastSentAt,
        });
    }
}

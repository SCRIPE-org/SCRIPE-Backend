using Compliance.Application.DTOs;
using Compliance.Domain.Interfaces;
using Core.Application.Common;

namespace Compliance.Application.Queries.Consent;

/// <summary>
/// Executes read operations to resolve the <see cref="GetConsentAnalytics"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetConsentAnalyticsQueryHandler(
    IConsentSnapshotRepository snapshotRepo,
    IConsentPurposeRepository purposeRepo
) : IRequestHandler<GetConsentAnalyticsQuery, Result<ConsentAnalyticsResponse>>
{
    public async Task<Result<ConsentAnalyticsResponse>> Handle(
        GetConsentAnalyticsQuery request,
        CancellationToken ct
    )
    {
        // Subjects requiring re-consent (tenant-scoped)
        var requireReConsent = await snapshotRepo.GetSubjectsRequiringReConsentAsync(
            request.TenantId,
            ct
        );

        // purposeId (Guid.ToString()) → count of subjects who have Granted for this tenant
        var optInCounts = await snapshotRepo.GetOptInRatesAsync(request.TenantId, ct);

        // Resolve purposeId → purposeKey for meaningful DTO keys
        var allPurposes = await purposeRepo.FindAsync(p => p.IsActive, ct);
        var purposeKeyMap = allPurposes.ToDictionary(p => p.Id.ToString(), p => p.Key);

        // Distinct subject count = unique subjects across all snapshots (union of opted-in counts).
        // Best approximation without a dedicated query: max of opt-in counts + re-consent queue.
        // Phase 2: add IConsentSnapshotRepository.GetDistinctSubjectCountAsync(tenantId).
        var maxGranted = optInCounts.Values.DefaultIfEmpty(0).Max();
        var totalSubjects = maxGranted + requireReConsent.Count;

        // purposeKey → opt-in % (0–100)
        var optInRates = new Dictionary<string, double>();
        foreach (var (purposeIdStr, grantedCount) in optInCounts)
        {
            var purposeKey = purposeKeyMap.TryGetValue(purposeIdStr, out var k) ? k : purposeIdStr;
            var percent =
                totalSubjects > 0 ? Math.Round((double)grantedCount / totalSubjects * 100, 1) : 0.0;
            optInRates[purposeKey] = percent;
        }

        return Result.Success(
            new ConsentAnalyticsResponse(
                OptInRates: optInRates,
                TotalSubjects: totalSubjects,
                SubjectsRequiringReConsent: requireReConsent.Count,
                GeneratedAt: DateTime.UtcNow
            )
        );
    }
}

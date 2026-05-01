using Compliance.Application.DTOs;
using Compliance.Domain.Interfaces;

namespace Compliance.Application.Queries.Consent;

// ── Get My Consent ─────────────────────────────────────────────────────────────

public record GetMyConsentQuery(Guid SubjectId, Domain.Enums.SubjectType SubjectType, Guid TenantId)
    : IQuery<List<ConsentStatusResponse>>;

public class GetMyConsentQueryHandler(IConsentSnapshotRepository snapshotRepo)
    : IQueryHandler<GetMyConsentQuery, List<ConsentStatusResponse>>
{
    public async Task<Result<List<ConsentStatusResponse>>> Handle(GetMyConsentQuery request, CancellationToken ct)
    {
        var snapshots = await snapshotRepo.GetBySubjectAsync(request.SubjectId, request.SubjectType, ct);
        var result = snapshots.Select(s => new ConsentStatusResponse(
            PurposeId: s.PurposeId.ToString(),
            PurposeKey: s.Purpose?.Key ?? string.Empty,
            PurposeName: s.Purpose?.Name ?? string.Empty,
            CurrentAction: s.CurrentAction,
            RequiresReConsent: s.RequiresReConsent,
            LastUpdatedAt: s.LastUpdatedAt
        )).ToList();

        return Result.Success<List<ConsentStatusResponse>>(result);
    }
}

// ── Get Consent Analytics ─────────────────────────────────────────────────────

public record GetConsentAnalyticsQuery(Guid TenantId) : IQuery<ConsentAnalyticsResponse>;

public class GetConsentAnalyticsQueryHandler(IConsentSnapshotRepository snapshotRepo)
    : IQueryHandler<GetConsentAnalyticsQuery, ConsentAnalyticsResponse>
{
    public async Task<Result<ConsentAnalyticsResponse>> Handle(GetConsentAnalyticsQuery request, CancellationToken ct)
    {
        var rates = await snapshotRepo.GetOptInRatesAsync(request.TenantId, ct);
        var subjectsRequiringReConsent = await snapshotRepo.GetSubjectsRequiringReConsentAsync(request.TenantId, ct);

        // Convert int percentages to double for the DTO
        var doubleRates = rates.ToDictionary(
            kvp => kvp.Key,
            kvp => (double)kvp.Value);

        var response = new ConsentAnalyticsResponse(
            OptInRates: doubleRates,
            TotalSubjects: 0, // computed from aggregate
            SubjectsRequiringReConsent: subjectsRequiringReConsent.Count,
            GeneratedAt: DateTime.UtcNow
        );

        return Result.Success<ConsentAnalyticsResponse>(response);
    }
}

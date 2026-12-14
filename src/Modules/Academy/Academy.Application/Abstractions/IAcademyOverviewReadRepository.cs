using Academy.Domain.Enums;

namespace Academy.Application.Abstractions;

/// <summary>
/// Minimal offering projection for Academy overview branch-scope and status aggregation.
/// </summary>
public sealed record AcademyOfferingScopeRow(Guid Id, Guid BranchId, OfferingStatus Status);

/// <summary>
/// SQL-projected read repository for <c>GetAcademyOverviewQueryHandler</c>, avoiding full-entity
/// materialization in RAM while remaining EF-free inside <c>Academy.Application</c> (BE-051).
/// </summary>
public interface IAcademyOverviewReadRepository
{
    Task<IReadOnlyList<AcademyOfferingScopeRow>> GetOfferingsBranchAndStatusAsync(
        Guid tenantId,
        CancellationToken ct = default
    );

    Task<int> CountActiveEnrolledAthletesAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid>? scopedOfferingIds,
        CancellationToken ct = default
    );

    Task<int> CountPendingTrialsAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid>? scopedOfferingIds,
        CancellationToken ct = default
    );
}

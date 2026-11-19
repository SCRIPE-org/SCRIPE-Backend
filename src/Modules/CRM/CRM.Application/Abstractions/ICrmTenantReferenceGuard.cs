using Core.Application.Common;

namespace CRM.Application.Abstractions;

/// <summary>
/// Consolidated tenant-membership verification contract for cross-entity CRM references
/// (parties, leads, users/admins, and organizational teams) to avoid wide constructor fan-out.
/// </summary>
public interface ICrmTenantReferenceGuard
{
    Task<Result<Guid>> VerifyPartyAsync(
        Guid tenantId,
        Guid partyOrRefId,
        CancellationToken ct = default
    );
    Task<Error?> VerifyLeadAsync(Guid tenantId, Guid leadId, CancellationToken ct = default);
    Task<Error?> VerifyActiveUserAsync(Guid tenantId, Guid userId, CancellationToken ct = default);
    Task<Error?> VerifyActiveTeamAsync(Guid tenantId, Guid teamId, CancellationToken ct = default);
}

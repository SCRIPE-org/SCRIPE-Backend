using Core.Application.Common;

namespace Core.Application.Abstractions;

/// <summary>
/// Minimal, tenant-scoped Party fact needed by other modules. Never PartyKernel's Party
/// entity — no owning-module type, EF navigation, or repository crosses this boundary.
/// </summary>
public sealed record PartySummary(Guid PartyId, Guid TenantId, string DisplayName);

/// <summary>
/// Cross-module read access to PartyKernel's Party aggregate.
///
/// PartyKernel is a mandatory Wave 2B dependency (D-25): composition fails if no
/// implementation is registered — there is no permissive no-op default. A foreign or
/// non-existent <paramref name="partyId"/> returns the identical NotFound outcome, so a
/// caller can never distinguish "does not exist" from "exists in another tenant"
/// (enumeration-safe).
/// </summary>
public interface IPartyReader
{
    Task<Result<PartySummary>> GetByIdAsync(
        Guid tenantId,
        Guid partyId,
        CancellationToken ct = default
    );
}

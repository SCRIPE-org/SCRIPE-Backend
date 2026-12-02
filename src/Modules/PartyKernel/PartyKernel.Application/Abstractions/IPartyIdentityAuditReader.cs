using PartyKernel.Application.DTOs;

namespace PartyKernel.Application.Abstractions;

/// <summary>Reads tenant-scoped Party/profile integrity counts without modifying data.</summary>
public interface IPartyIdentityAuditReader
{
    Task<PartyIdentityAuditResponse> GetForTenantAsync(
        Guid tenantId,
        CancellationToken ct = default
    );
}

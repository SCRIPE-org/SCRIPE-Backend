using Core.Application.Common;
using PartyKernel.Domain.Enums;

namespace PartyKernel.Application.Abstractions;

/// <summary>A deliberately small, canonical Party projection for contact selection.</summary>
public sealed record PartyContactLookupRecord(
    Guid PartyId,
    PartyType Type,
    string DisplayName,
    string? FullName,
    string? LegalName,
    DateTime CreatedAt
);

/// <summary>
/// Reads only active, type-coherent Party/profile pairs owned by the requested tenant.
/// Implementations must not broaden scope based on request-supplied tenant identifiers.
/// </summary>
public interface IPartyContactLookupReader
{
    Task<PagedResult<PartyContactLookupRecord>> SearchAsync(
        Guid tenantId,
        PartyType type,
        int page,
        int pageSize,
        string? search,
        CancellationToken ct = default
    );
}

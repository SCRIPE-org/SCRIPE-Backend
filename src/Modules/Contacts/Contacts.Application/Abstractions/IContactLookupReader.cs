using Core.Application.Common;
using Contacts.Domain.Enums;

namespace Contacts.Application.Abstractions;

/// <summary>A deliberately small, canonical Contact projection for contact selection.</summary>
public sealed record PartyContactLookupRecord(
    Guid ContactId,
    ContactType Type,
    string DisplayName,
    string? FullName,
    string? LegalName,
    DateTime CreatedAt
);

/// <summary>
/// Reads only active, type-coherent Contact/profile pairs owned by the requested tenant.
/// Implementations must not broaden scope based on request-supplied tenant identifiers.
/// </summary>
public interface IPartyContactLookupReader
{
    Task<PagedResult<PartyContactLookupRecord>> SearchAsync(
        Guid tenantId,
        ContactType type,
        int page,
        int pageSize,
        string? search,
        CancellationToken ct = default
    );
}

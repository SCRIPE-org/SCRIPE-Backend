using Core.Application.Common;

namespace Core.Application.Abstractions;

/// <summary>
/// Minimal, tenant-scoped Contact fact needed by other modules. Never Contacts' Contact
/// entity — no owning-module type, EF navigation, or repository crosses this boundary.
/// </summary>
public sealed record ContactSummary(Guid ContactId, Guid TenantId, string DisplayName);

/// <summary>
/// Cross-module read access to Contacts' Contact aggregate.
///
/// Contacts is a mandatory dependency (D-25): composition fails if no
/// implementation is registered — there is no permissive no-op default. A foreign or
/// non-existent <paramref name="contactId"/> returns the identical NotFound outcome, so a
/// caller can never distinguish "does not exist" from "exists in another tenant"
/// (enumeration-safe).
/// </summary>
public interface IContactReader
{
    Task<Result<ContactSummary>> GetByIdAsync(
        Guid tenantId,
        Guid contactId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Batch-resolves display names for <paramref name="contactIds"/> strictly scoped to
    /// <paramref name="tenantId"/>. Foreign, soft-deleted, or non-existent contact identifiers
    /// are omitted from the returned dictionary (enumeration-safe).
    /// </summary>
    Task<IReadOnlyDictionary<Guid, string>> GetDisplayNamesByIdsAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> contactIds,
        CancellationToken ct = default
    );
}

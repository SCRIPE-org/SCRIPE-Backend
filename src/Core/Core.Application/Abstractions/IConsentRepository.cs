using Core.Domain.Entities;
using Core.Domain.Enums;

namespace Core.Application.Abstractions;

/// <summary>
/// Repository for managing consent records.
/// </summary>
public interface IConsentRepository
{
    /// <summary>
    /// Gets all consent records for a user or email within a tenant.
    /// </summary>
    Task<IReadOnlyList<ConsentRecord>> GetConsentsAsync(
        Guid tenantId,
        Guid? userId = null,
        string? email = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Gets the current consent status for a specific purpose.
    /// Returns the latest consent record for the active T&C version.
    /// </summary>
    Task<ConsentRecord?> GetConsentAsync(
        Guid tenantId,
        Guid userId,
        string purpose,
        CancellationToken ct = default
    );

    /// <summary>
    /// Records a consent grant.
    /// </summary>
    Task<ConsentRecord> GrantConsentAsync(
        ConsentRecord consent,
        CancellationToken ct = default
    );

    /// <summary>
    /// Withdraws consent for a specific purpose.
    /// Sets Status = Withdrawn and records WithdrawnAt timestamp.
    /// </summary>
    Task WithdrawConsentAsync(
        Guid tenantId,
        Guid userId,
        string purpose,
        CancellationToken ct = default
    );

    /// <summary>
    /// Expires all consents for a specific purpose when T&C version changes.
    /// </summary>
    Task ExpireConsentsForVersionChangeAsync(
        Guid tenantId,
        string purpose,
        int newVersion,
        CancellationToken ct = default
    );

    /// <summary>
    /// Gets the full consent history for a user (all versions, all purposes).
    /// Used for compliance evidence packages.
    /// </summary>
    Task<IReadOnlyList<ConsentRecord>> GetConsentHistoryAsync(
        Guid tenantId,
        Guid userId,
        CancellationToken ct = default
    );
}

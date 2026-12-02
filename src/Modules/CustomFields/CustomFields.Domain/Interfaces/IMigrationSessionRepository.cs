using Core.Domain.Abstractions;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Domain.Interfaces;

/// <summary>
/// Repository interface for tracking custom field ciphertext rewrap migration sessions.
/// </summary>
public interface IMigrationSessionRepository : IRepository<CustomFieldMigrationSession, Guid>
{
    /// <summary>
    /// Gets the most recent active or pending migration session for a tenant.
    /// </summary>
    Task<CustomFieldMigrationSession?> GetActiveSessionAsync(
        Guid tenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Gets the most recent active platform-wide migration session.
    /// </summary>
    Task<CustomFieldMigrationSession?> GetActivePlatformSessionAsync(
        CancellationToken ct = default
    );

    /// <summary>
    /// Gets paginated migration sessions for audit and history tracking.
    /// </summary>
    Task<(IReadOnlyList<CustomFieldMigrationSession> Items, int TotalCount)> GetPagedSessionsAsync(
        Guid? tenantId,
        int page,
        int pageSize,
        CancellationToken ct = default
    );
}

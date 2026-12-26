using Core.Application.Common;

namespace Core.Application.Abstractions;

/// <summary>
/// Minimal, tenant-scoped User fact needed by other modules. Never Identity's User
/// entity — no owning-module type, EF navigation, or repository crosses this boundary.
/// </summary>
public sealed record UserSummary(
    Guid UserId,
    Guid TenantId,
    string Username,
    string Email,
    string? Locale = null
);

/// <summary>
/// Cross-module read access to Identity's User aggregate.
///
/// Identity is a mandatory Wave 2B dependency (D-25): composition fails if no
/// implementation is registered — there is no permissive no-op default. A foreign or
/// non-existent <paramref name="userId"/> returns the identical NotFound outcome, so a
/// caller can never distinguish "does not exist" from "exists in another tenant"
/// (enumeration-safe). A system user (TenantId is null on the underlying entity) can
/// never match a caller-supplied tenantId, so it is never resolvable through this reader.
/// </summary>
public interface IUserReader
{
    Task<Result<UserSummary>> GetByIdAsync(
        Guid tenantId,
        Guid userId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Resolves legacy untyped identifiers only when they identify an active, non-deleted
    /// tenant user and no customer account with the same identifier in that tenant.
    /// Filtered or deleted customer accounts still make an identifier ambiguous.
    /// </summary>
    Task<IReadOnlySet<Guid>> GetUnambiguousOperationalUserIdsAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> candidateIds,
        CancellationToken ct = default
    );

    Task<IReadOnlyList<UserSummary>> GetUsersWithPermissionAsync(
        Guid tenantId,
        string permission,
        Guid? branchId = null,
        CancellationToken ct = default
    );
}

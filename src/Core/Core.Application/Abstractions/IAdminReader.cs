using Core.Application.Common;

namespace Core.Application.Abstractions;

/// <summary>
/// Minimal, tenant-scoped Admin fact needed by other modules. Never Identity's Admin
/// entity — no owning-module type, EF navigation, or repository crosses this boundary.
/// </summary>
public sealed record AdminSummary(
    Guid AdminId,
    Guid TenantId,
    string Username,
    string Email,
    string? Locale = null
);

/// <summary>
/// Cross-module read access to Identity's Admin aggregate.
///
/// Identity is a mandatory Wave 2B dependency (D-25): composition fails if no
/// implementation is registered — there is no permissive no-op default. A foreign or
/// non-existent <paramref name="adminId"/> returns the identical NotFound outcome, so a
/// caller can never distinguish "does not exist" from "exists in another tenant"
/// (enumeration-safe). A system admin (TenantId is null on the underlying entity) can
/// never match a caller-supplied tenantId, so it is never resolvable through this reader.
/// </summary>
public interface IAdminReader
{
    Task<Result<AdminSummary>> GetByIdAsync(
        Guid tenantId,
        Guid adminId,
        CancellationToken ct = default
    );

    Task<IReadOnlyList<AdminSummary>> GetAdminsWithPermissionAsync(
        Guid tenantId,
        string permission,
        Guid? branchId = null,
        CancellationToken ct = default
    );
}

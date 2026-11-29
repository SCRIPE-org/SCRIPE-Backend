using Core.Domain.Abstractions;
using CustomFields.Domain.Entities;

namespace CustomFields.Domain.Interfaces;

/// <summary>
/// OptionSet repository interface (P-4). The mutable parent of the option-set version chain.
/// </summary>
public interface IOptionSetRepository : IRepository<OptionSet, Guid>
{
    /// <summary>
    /// Whether a set with this stable key is already visible to the caller.
    ///
    /// <para>
    /// <b>The real enforcement, not a convenience check.</b> The unique index on
    /// <c>(TenantId, StableKey)</c> cannot protect platform-owned rows: <c>TenantId</c> is nullable,
    /// so the index is auto-filtered to <c>TenantId IS NOT NULL</c> on SqlServer and Oracle and
    /// treats NULLs as distinct on PostgreSql. Two platform sets could therefore share a key on
    /// every provider without the database objecting -- and a schema export would then hold two rows
    /// claiming the same portable identity. Identical situation to
    /// <see cref="IFieldGroupRepository.StableKeyExistsAsync"/>.
    /// </para>
    ///
    /// <para>
    /// Scope is the ambient tenant filter, which admits the caller's own tenant rows AND
    /// platform-owned (<c>TenantId == null</c>) ones. For a Super Admin creating a platform set the
    /// ambient tenant is null, so the check collapses to exactly the platform rows -- precisely the
    /// <c>(TenantId, StableKey)</c> pair the index cannot police. For a tenant creating its own set
    /// the check is deliberately one row-set WIDER than the index: a tenant key that shadows a
    /// platform key of the same name would make "the set called countries" ambiguous on every
    /// import, export and bind-by-key path, so it is refused rather than silently resolved.
    /// </para>
    ///
    /// <para>
    /// Soft-deleted rows are deliberately INCLUDED, exactly as
    /// <c>IFieldGroupRepository.StableKeyExistsAsync</c> documents: the index has no filter, so it
    /// still counts them, and excluding them here would let this check pass and then have
    /// SaveChanges throw. The key frees up when the cleanup job purges the row, not when it is
    /// soft-deleted.
    /// </para>
    /// </summary>
    Task<bool> StableKeyExistsAsync(
        string stableKey,
        Guid? excludeId = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Every non-deleted set visible to the caller -- own-tenant plus platform-owned -- ordered for
    /// an admin list screen.
    /// </summary>
    Task<IReadOnlyList<OptionSet>> GetAllVisibleAsync(CancellationToken ct = default);
}

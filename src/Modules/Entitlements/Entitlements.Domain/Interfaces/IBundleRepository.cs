using Core.Domain.Abstractions;
using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Interfaces;

/// <summary>
/// Bundle repository interface.
/// </summary>
public interface IBundleRepository : IRepository<Bundle, Guid>
{
    /// <summary>Get paginated list of bundles with optional search.</summary>
    Task<(IReadOnlyList<Bundle> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        CancellationToken ct = default
    );

    /// <summary>Check if a bundle with the given name already exists.</summary>
    Task<bool> NameExistsAsync(string name, Guid? excludeId = null, CancellationToken ct = default);

    /// <summary>Get a bundle with all its rules eagerly loaded.</summary>
    Task<Bundle?> GetWithRulesAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Atomically replace ALL permission + feature rules for a bundle using raw SQL.
    /// Bypasses the EF change tracker and soft-delete interceptor entirely.
    /// </summary>
    Task ReplaceRulesAsync(
        Guid bundleId,
        IReadOnlyList<(string PermissionCode, string Mode)> permissionRules,
        IReadOnlyList<(string FeatureName, string Value)> featureRules,
        CancellationToken ct = default
    );
}

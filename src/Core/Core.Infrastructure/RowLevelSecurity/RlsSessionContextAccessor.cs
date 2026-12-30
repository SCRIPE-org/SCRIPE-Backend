using Core.Application.Abstractions;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Persistence;

namespace Core.Infrastructure.RowLevelSecurity;

/// <summary>
/// Scoped resolver that captures the active <see cref="RlsSessionContextSnapshot"/> from
/// <see cref="ICurrentUser"/>, <see cref="IRlsElevationScope"/>, <see cref="SeedingScope"/>,
/// and <see cref="RlsHierarchyScope"/>.
/// </summary>
public sealed class RlsSessionContextAccessor : IRlsContextAccessor
{
    private readonly ICurrentUser? _currentUser;
    private readonly IRlsElevationScope? _elevationScope;

    /// <summary>
    /// Initializes a new instance of the <see cref="RlsSessionContextAccessor"/> class.
    /// </summary>
    /// <param name="currentUser">Optional scoped current user context.</param>
    /// <param name="elevationScope">Optional RLS elevation scope manager.</param>
    public RlsSessionContextAccessor(
        ICurrentUser? currentUser = null,
        IRlsElevationScope? elevationScope = null
    )
    {
        _currentUser = currentUser;
        _elevationScope = elevationScope;
    }

    /// <inheritdoc />
    public RlsSessionContextSnapshot Capture()
    {
        var effectiveTenantId = NormalizeGuid(
            _currentUser?.EffectiveTenantId ?? _currentUser?.TenantId
        );
        var homeTenantId = NormalizeGuid(_currentUser?.ClaimTenantId);

        var elevationReason = _elevationScope?.CurrentReason ?? RlsElevationScope.AmbientReason;
        if (elevationReason == RlsElevationReason.None && SeedingScope.IsActive)
        {
            elevationReason = RlsElevationReason.SystemSeeder;
        }

        var allowedTenantIds = RlsHierarchyScope.CurrentAllowedTenantIds;

        // Platform scope applies ONLY to authenticated platform operators operating without
        // a home tenant or active tenant drill-down context. Unauthenticated callers fail closed.
        var isPlatformScope =
            _currentUser is { IsAuthenticated: true, IsOperationalUser: true }
            && !homeTenantId.HasValue
            && !effectiveTenantId.HasValue;

        return new RlsSessionContextSnapshot(
            EffectiveTenantId: effectiveTenantId,
            HomeTenantId: homeTenantId,
            AllowedTenantIds: allowedTenantIds,
            IsPlatformScope: isPlatformScope,
            ElevationReason: elevationReason
        );
    }

    private static Guid? NormalizeGuid(Guid? value) =>
        value.HasValue && value.Value != Guid.Empty ? value.Value : null;
}

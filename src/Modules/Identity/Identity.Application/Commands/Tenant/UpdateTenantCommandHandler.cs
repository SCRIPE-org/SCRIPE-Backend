using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Handler for UpdateTenantCommand
/// </summary>
public sealed class UpdateTenantCommandHandler : IRequestHandler<UpdateTenantCommand, Result>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IDataScopeService _dataScopeService;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly ITenantGuardianService? _guardianService;
    private readonly IStaticNavigationCatalogInvalidator? _catalogInvalidator;
    private readonly IVerifiedOriginEvaluator? _verifiedOriginEvaluator;
    private readonly ICacheService? _cacheService;

    /// <summary>
    /// Initializes a new instance of <see cref="UpdateTenantCommandHandler"/>.
    /// </summary>
    /// <param name="tenantRepository">Tenant repository.</param>
    /// <param name="idEncryption">Identifier encryption service.</param>
    /// <param name="unitOfWork">Identity unit of work.</param>
    /// <param name="dataScopeService">Tenant data-scope resolver.</param>
    /// <param name="permissionCache">Admin permission cache invalidated on deactivation.</param>
    /// <param name="currentUser">Authenticated caller context.</param>
    /// <param name="localizer">Localized message provider.</param>
    /// <param name="guardianService">Optional guardian policy service protecting internal tenants.</param>
    /// <param name="catalogInvalidator">Optional static catalog invalidator for tenant activity/hierarchy caches.</param>
    /// <param name="verifiedOriginEvaluator">Optional custom-domain origin evaluator evicted on tenant activity changes.</param>
    /// <param name="cacheService">Optional cache service for tenant-scoped eviction across platform-admin invocations.</param>
    public UpdateTenantCommandHandler(
        ITenantRepository tenantRepository,
        IIdEncryptionService idEncryption,
        IIdentityUnitOfWork unitOfWork,
        IDataScopeService dataScopeService,
        IAdminPermissionCache permissionCache,
        ICurrentUser currentUser,
        ILocalizer localizer,
        ITenantGuardianService? guardianService = null,
        IStaticNavigationCatalogInvalidator? catalogInvalidator = null,
        IVerifiedOriginEvaluator? verifiedOriginEvaluator = null,
        ICacheService? cacheService = null
    )
    {
        _tenantRepository = tenantRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _dataScopeService = dataScopeService;
        _permissionCache = permissionCache;
        _currentUser = currentUser;
        _l = localizer;
        _guardianService = guardianService;
        _catalogInvalidator = catalogInvalidator;
        _verifiedOriginEvaluator = verifiedOriginEvaluator;
        _cacheService = cacheService;
    }

    /// <summary>
    /// Updates profile metadata, region, timezone, and activation status of an existing tenant,
    /// while preserving immutability of deactivation, country code, and time zone on internal workspaces.
    /// </summary>
    /// <param name="request">The tenant update command payload.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A <see cref="Result"/> indicating success or the authorization/validation error.</returns>
    public async Task<Result> Handle(UpdateTenantCommand request, CancellationToken ct)
    {
        var idDecrypted = _idEncryption.TryDecrypt(request.Id);
        if (idDecrypted is null || idDecrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("tenant") }]
            );
        }
        var id = idDecrypted.Value;

        if (!_currentUser.HasPermission("tenants.update") || !_currentUser.CanAccessTenant(id))
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        var tenant = await _tenantRepository.GetByIdAsync(id, ct);
        if (tenant == null || tenant.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        // Validate Data Scope BEFORE RowVersion to prevent cross-tenant 409 existence oracles.
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "tenants.update",
            ct
        );
        if (accessibleTenantIds != null)
        {
            if (!accessibleTenantIds.Contains(tenant.Id))
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
            }
        }

        if (
            request.RowVersion is { Length: > 0 }
            && tenant.RowVersion is { Length: > 0 }
            && !tenant.RowVersion.SequenceEqual(request.RowVersion)
        )
        {
            var conflictMsg = _l["entity.concurrencyConflict"];
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                string.IsNullOrWhiteSpace(conflictMsg)
                || conflictMsg == "entity.concurrencyConflict"
                    ? "The tenant record was modified by another operation. Please refresh and retry."
                    : conflictMsg
            );
        }

        var isInternalTenant = tenant.IsInternal;

        if (isInternalTenant && !request.IsActive)
        {
            if (_guardianService is not null)
            {
                var guardResult = await _guardianService.ValidateTenantDeactivation(
                    tenant.Id,
                    request.IsActive,
                    ct
                );
                if (guardResult.IsFailure)
                    return guardResult;
            }

            return Error.Forbidden(ErrorCodes.Forbidden, _l["tenant.internalDeactivateForbidden"]);
        }

        var normalizedCountryCode = request.CountryCode?.Trim().ToUpperInvariant();
        var normalizedTimeZone = request.TimeZone?.Trim();

        if (isInternalTenant)
        {
            var currentCountryCode = tenant.CountryCode?.Trim().ToUpperInvariant();
            var countryChanged =
                normalizedCountryCode is not null
                && !string.Equals(
                    normalizedCountryCode,
                    currentCountryCode,
                    StringComparison.Ordinal
                );

            var currentTimeZone = tenant.TimeZone?.Trim();
            var timeZoneChanged =
                normalizedTimeZone is not null
                && !string.Equals(normalizedTimeZone, currentTimeZone, StringComparison.Ordinal);

            if (countryChanged || timeZoneChanged)
            {
                return Error.Forbidden(ErrorCodes.Forbidden, _l["tenant.internalLocaleImmutable"]);
            }
        }

        // GAP-M5 FIX: Track whether IsActive is being turned OFF so we can invalidate the
        // permission cache immediately after saving. Without this, deactivated-tenant admins
        // can keep making API requests until their current permission cache entries expire
        // (up to 10 min sliding / 30 min absolute).
        var wasActive = tenant.IsActive;

        tenant.Name = request.Name;
        tenant.Description = request.Description;
        tenant.Address = request.Address;
        if (normalizedCountryCode is not null)
            tenant.CountryCode = normalizedCountryCode;
        if (normalizedTimeZone is not null)
            tenant.TimeZone = normalizedTimeZone;
        tenant.IsActive = request.IsActive;
        tenant.AdvanceRowVersion();

        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex.GetType().Name == "DbUpdateConcurrencyException")
        {
            var conflictMsg = _l["entity.concurrencyConflict"];
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                string.IsNullOrWhiteSpace(conflictMsg)
                || conflictMsg == "entity.concurrencyConflict"
                    ? "The tenant record was modified by another operation. Please refresh and retry."
                    : conflictMsg
            );
        }

        // GAP-M5: If the tenant was deactivated, evict all cached permissions so that
        // in-flight requests with existing tokens are rejected on their NEXT API call.
        // JWT tokens themselves remain valid until expiry, but the permission cache
        // check ensures they return 403 on any permission-gated endpoint.
        if (wasActive != request.IsActive)
        {
            _catalogInvalidator?.InvalidateTenantActivity();
            if (_verifiedOriginEvaluator is not null)
            {
                await _verifiedOriginEvaluator.EvictTenantDomainsAsync(tenant.Id, ct);
            }
        }

        if (wasActive && !request.IsActive)
        {
            _permissionCache.InvalidateAll();
        }

        if (_cacheService is not null)
        {
            await CacheGenerationFence.BumpGenerationAsync(
                _cacheService,
                CacheGenerationFence.BuildTenantSettingsGenerationKey(tenant.Id),
                ct: ct
            );
            await _cacheService.RemoveByPrefixAsync(
                TenantCacheScope.BuildScopedPrefix(tenant.Id, "Tenant:"),
                ct
            );
            await _cacheService.RemoveByPrefixAsync(
                TenantCacheScope.BuildScopedPrefix(tenant.Id, "TenantSettings:"),
                ct
            );

            var descendantIds = await _tenantRepository.GetDescendantIdsAsync(tenant.Id, ct) ?? [];
            foreach (var descendantId in descendantIds.Distinct())
            {
                await CacheGenerationFence.BumpGenerationAsync(
                    _cacheService,
                    CacheGenerationFence.BuildTenantSettingsGenerationKey(descendantId),
                    ct: ct
                );
                await _cacheService.RemoveByPrefixAsync(
                    TenantCacheScope.BuildScopedPrefix(descendantId, "Tenant:"),
                    ct
                );
                await _cacheService.RemoveByPrefixAsync(
                    TenantCacheScope.BuildScopedPrefix(descendantId, "TenantSettings:"),
                    ct
                );
            }
        }

        return Result.Success();
    }
}

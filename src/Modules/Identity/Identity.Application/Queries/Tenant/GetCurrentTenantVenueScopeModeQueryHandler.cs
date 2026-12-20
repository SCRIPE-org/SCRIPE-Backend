using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Handles <see cref="GetCurrentTenantVenueScopeModeQuery"/> with strict tenant scoping and zero DB writes.
/// </summary>
public sealed class GetCurrentTenantVenueScopeModeQueryHandler
    : IRequestHandler<GetCurrentTenantVenueScopeModeQuery, Result<TenantVenueScopeModeDto>>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly ISecurityPolicyService? _securityPolicyService;

    /// <summary>Initializes a new instance of <see cref="GetCurrentTenantVenueScopeModeQueryHandler"/>.</summary>
    public GetCurrentTenantVenueScopeModeQueryHandler(
        ITenantRepository tenantRepository,
        ICurrentUser currentUser,
        ILocalizer localizer,
        ISecurityPolicyService? securityPolicyService = null
    )
    {
        _tenantRepository = tenantRepository;
        _currentUser = currentUser;
        _l = localizer;
        _securityPolicyService = securityPolicyService;
    }

    /// <inheritdoc />
    public async Task<Result<TenantVenueScopeModeDto>> Handle(
        GetCurrentTenantVenueScopeModeQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.EffectiveTenantId is not Guid tenantId || tenantId == Guid.Empty)
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "An active tenant context is required to view venue scope mode."
            );
        }

        if (
            !_currentUser.HasPermission("tenant_settings.view")
            || !_currentUser.CanAccessTenant(tenantId)
        )
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"] ?? "Forbidden");
        }

        var tenant = await _tenantRepository.GetByIdWithSettingsReadOnlyAsync(tenantId, ct);
        if (tenant == null || tenant.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        // Match GetCurrentTenantSettingsQueryHandler: resolve effective inherited settings on read
        // (while preserving the child tenant's own RowVersion token for subsequent PUT concurrency checks).
        var effectiveSettings = tenant.Settings
            ?? (
                _securityPolicyService is not null
                    ? await _securityPolicyService.GetEffectiveTenantSettingsAsync(tenantId, ct)
                    : null
            );
        var mode = effectiveSettings?.VenueOperatorScopeMode ?? VenueOperatorScopeMode.TenantWide;
        var rowVersion = tenant.Settings is not null
            ? tenant.Settings.RowVersion
            : tenant.RowVersion;

        return new TenantVenueScopeModeDto(mode, mode, rowVersion);
    }
}

using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Retrieves the authoritative <see cref="VenueOperatorScopeMode"/> for the caller's active tenant
/// with zero database writes.
/// </summary>
public sealed record GetCurrentTenantVenueScopeModeQuery()
    : IQuery<Result<TenantVenueScopeModeDto>>,
        IRequireFeature
{
    /// <summary>Feature key gating tenant settings configuration.</summary>
    public string RequiredFeatureName => "Tenancy.Settings.Enabled";
}

/// <summary>
/// Handles <see cref="GetCurrentTenantVenueScopeModeQuery"/> with strict tenant scoping and zero DB writes.
/// </summary>
public sealed class GetCurrentTenantVenueScopeModeQueryHandler
    : IRequestHandler<GetCurrentTenantVenueScopeModeQuery, Result<TenantVenueScopeModeDto>>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    /// <summary>Initializes a new instance of <see cref="GetCurrentTenantVenueScopeModeQueryHandler"/>.</summary>
    public GetCurrentTenantVenueScopeModeQueryHandler(
        ITenantRepository tenantRepository,
        ICurrentUser currentUser,
        ILocalizer localizer
    )
    {
        _tenantRepository = tenantRepository;
        _currentUser = currentUser;
        _l = localizer;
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

        var mode = tenant.Settings?.VenueOperatorScopeMode ?? VenueOperatorScopeMode.TenantWide;
        var rowVersion = tenant.Settings is not null
            ? tenant.Settings.RowVersion
            : tenant.RowVersion;

        return new TenantVenueScopeModeDto(mode, mode, rowVersion);
    }
}

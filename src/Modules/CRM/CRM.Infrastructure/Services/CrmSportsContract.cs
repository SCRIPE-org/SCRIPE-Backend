using Core.Application.Abstractions;
using Core.Application.Abstractions.Commercial;
using Core.Application.Abstractions.Sports;
using Core.Application.Common;
using Core.Application.Localization;
using CRM.Application.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace CRM.Infrastructure.Services;

/// <summary>
/// CRM Infrastructure adapter delegating <see cref="ICrmSportsContract"/> calls
/// to the canonical <see cref="ISportsCoreContract"/> Shared Kernel contract when SportsCore
/// is deployed and enabled for the active tenant. Fails closed with
/// <c>crm.sportsCapabilityDisabled</c> when absent or disabled.
/// </summary>
public sealed class CrmSportsContract : ICrmSportsContract
{
    private const string SportsCapabilityDisabledCode = "crm.sportsCapabilityDisabled";
    private const string DefaultSportsDisabledMessage =
        "Sports capabilities are unavailable because SportsCore is not enabled or deployed for this organization.";

    private readonly ISportsCoreContract? _sportsCoreContract;
    private readonly ICommercialCapabilityResolver? _capabilityResolver;
    private readonly ICurrentUser? _currentUser;
    private readonly ILocalizer? _localizer;

    /// <summary>
    /// Initializes a new instance of the <see cref="CrmSportsContract"/> class with optional SportsCore integration.
    /// </summary>
    [ActivatorUtilitiesConstructor]
    public CrmSportsContract(
        ISportsCoreContract? sportsCoreContract = null,
        ICommercialCapabilityResolver? capabilityResolver = null,
        ICurrentUser? currentUser = null,
        ILocalizer? localizer = null
    )
    {
        _sportsCoreContract = sportsCoreContract;
        _capabilityResolver = capabilityResolver;
        _currentUser = currentUser;
        _localizer = localizer;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="CrmSportsContract"/> class for isolated callers.
    /// </summary>
    public CrmSportsContract(ISportsCoreContract sportsCoreContract)
        : this(sportsCoreContract, null, null, null) { }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<SportDto>>> GetActiveSportsAsync(
        CancellationToken ct = default
    )
    {
        if (!await IsSportsCoreAvailableAsync(null, ct))
        {
            return SportsDisabledError();
        }

        return await _sportsCoreContract!.GetActiveSportsAsync(ct);
    }

    /// <inheritdoc />
    public async Task<Result<bool>> IsSportValidAsync(Guid sportId, CancellationToken ct = default)
    {
        if (!await IsSportsCoreAvailableAsync(null, ct))
        {
            return SportsDisabledError();
        }

        return await _sportsCoreContract!.IsSportValidAsync(sportId, ct);
    }

    /// <inheritdoc />
    public async Task<Result<AthleteProfileDto>> GetOrCreateAthleteProfileAsync(
        Guid tenantId,
        Guid canonicalContactId,
        CancellationToken ct = default
    )
    {
        if (!await IsSportsCoreAvailableAsync(tenantId, ct))
        {
            return SportsDisabledError();
        }

        return await _sportsCoreContract!.GetOrCreateAthleteProfileAsync(tenantId, canonicalContactId, ct);
    }

    /// <inheritdoc />
    public async Task<
        Result<IReadOnlyList<AthleteSportParticipationDto>>
    > GetAthleteParticipationsAsync(
        Guid athleteProfileId,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        if (!await IsSportsCoreAvailableAsync(tenantId, ct))
        {
            return SportsDisabledError();
        }

        return await _sportsCoreContract!.GetAthleteParticipationsAsync(
            athleteProfileId,
            tenantId,
            ct
        );
    }

    private async Task<bool> IsSportsCoreAvailableAsync(
        Guid? explicitTenantId,
        CancellationToken ct
    )
    {
        if (_sportsCoreContract is null)
        {
            return false;
        }

        if (_capabilityResolver is null)
        {
            return true;
        }

        var contextTenantId = _currentUser?.EffectiveTenantId;
        var targetTenantId = explicitTenantId is { } exp && exp != Guid.Empty ? exp : Guid.Empty;
        var primaryTenantId =
            contextTenantId is { } ctx && ctx != Guid.Empty ? ctx : targetTenantId;

        if (primaryTenantId == Guid.Empty)
        {
            return false;
        }

        var primaryCapabilities = await _capabilityResolver.ResolveAsync(primaryTenantId, ct);
        if (!primaryCapabilities.CanUseSportsCore)
        {
            return false;
        }

        if (targetTenantId != Guid.Empty && targetTenantId != primaryTenantId)
        {
            var targetCapabilities = await _capabilityResolver.ResolveAsync(targetTenantId, ct);
            return targetCapabilities.CanUseSportsCore;
        }

        return true;
    }

    private Error SportsDisabledError()
    {
        var localized = _localizer?[SportsCapabilityDisabledCode];
        var message =
            string.IsNullOrWhiteSpace(localized) || localized == SportsCapabilityDisabledCode
                ? DefaultSportsDisabledMessage
                : localized;
        return Error.Forbidden(SportsCapabilityDisabledCode, message);
    }
}

using Core.Application.Abstractions;
using Core.Application.Abstractions.Commercial;
using Core.Application.Abstractions.Sports;
using Core.Application.Common;
using Microsoft.Extensions.DependencyInjection;
using Venue.Application.Contracts;

namespace Venue.Infrastructure.Services;

/// <summary>
/// Venue Infrastructure adapter delegating <see cref="IVenueSportsContract"/> calls
/// to the canonical <see cref="ISportsCoreContract"/> Shared Kernel contract when SportsCore
/// is deployed and enabled for the active tenant.
/// </summary>
public sealed class VenueSportsContract : IVenueSportsContract
{
    private readonly ISportsCoreContract? _sportsCoreContract;
    private readonly ICommercialCapabilityResolver? _capabilityResolver;
    private readonly ICurrentUser? _currentUser;

    [ActivatorUtilitiesConstructor]
    public VenueSportsContract(
        ISportsCoreContract? sportsCoreContract = null,
        ICommercialCapabilityResolver? capabilityResolver = null,
        ICurrentUser? currentUser = null
    )
    {
        _sportsCoreContract = sportsCoreContract;
        _capabilityResolver = capabilityResolver;
        _currentUser = currentUser;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="VenueSportsContract"/> class for isolated callers.
    /// </summary>
    public VenueSportsContract(ISportsCoreContract sportsCoreContract)
        : this(sportsCoreContract, null, null) { }

    public async Task<Result<IReadOnlyList<SportDto>>> GetActiveSportsAsync(
        CancellationToken ct = default
    )
    {
        if (!await IsSportsCoreAvailableAsync(ct))
        {
            return Result.Success<IReadOnlyList<SportDto>>(Array.Empty<SportDto>());
        }

        return await _sportsCoreContract!.GetActiveSportsAsync(ct);
    }

    public async Task<Result<SportDto?>> GetSportByIdAsync(
        Guid sportId,
        CancellationToken ct = default
    )
    {
        if (!await IsSportsCoreAvailableAsync(ct))
        {
            return Result.Success<SportDto?>(null);
        }

        return await _sportsCoreContract!.GetSportByIdAsync(sportId, ct);
    }

    public async Task<Result<bool>> IsSportValidAsync(Guid sportId, CancellationToken ct = default)
    {
        if (!await IsSportsCoreAvailableAsync(ct))
        {
            return Result.Success(false);
        }

        return await _sportsCoreContract!.IsSportValidAsync(sportId, ct);
    }

    private async Task<bool> IsSportsCoreAvailableAsync(CancellationToken ct)
    {
        if (_sportsCoreContract is null)
        {
            return false;
        }

        if (_capabilityResolver is null)
        {
            return true;
        }

        var tenantId = _currentUser?.EffectiveTenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return false;
        }

        var capabilities = await _capabilityResolver.ResolveAsync(tenantId.Value, ct);
        return capabilities.CanUseSportsCore;
    }
}

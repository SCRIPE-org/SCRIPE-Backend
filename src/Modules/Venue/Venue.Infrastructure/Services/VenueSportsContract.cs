using Core.Application.Abstractions.Sports;
using Core.Application.Common;
using Venue.Application.Contracts;

namespace Venue.Infrastructure.Services;

/// <summary>
/// Venue Infrastructure adapter delegating <see cref="IVenueSportsContract"/> calls
/// to the canonical <see cref="ISportsCoreContract"/> Shared Kernel contract.
/// </summary>
public sealed class VenueSportsContract(ISportsCoreContract sportsCoreContract) : IVenueSportsContract
{
    public Task<Result<IReadOnlyList<SportDto>>> GetActiveSportsAsync(
        CancellationToken ct = default
    ) => sportsCoreContract.GetActiveSportsAsync(ct);

    public Task<Result<SportDto?>> GetSportByIdAsync(
        Guid sportId,
        CancellationToken ct = default
    ) => sportsCoreContract.GetSportByIdAsync(sportId, ct);

    public Task<Result<bool>> IsSportValidAsync(
        Guid sportId,
        CancellationToken ct = default
    ) => sportsCoreContract.IsSportValidAsync(sportId, ct);
}

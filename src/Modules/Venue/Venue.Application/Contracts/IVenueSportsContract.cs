using Core.Application.Abstractions.Sports;
using Core.Application.Common;

namespace Venue.Application.Contracts;

/// <summary>
/// Slim Venue ACL contract delegating canonical sports taxonomy lookups to SportsCore
/// without creating direct cross-module dependencies.
/// </summary>
public interface IVenueSportsContract
{
    /// <summary>Returns all active canonical sports available for facility usage classification.</summary>
    Task<Result<IReadOnlyList<SportDto>>> GetActiveSportsAsync(CancellationToken ct = default);

    /// <summary>Retrieves an active canonical sport by identifier.</summary>
    Task<Result<SportDto?>> GetSportByIdAsync(Guid sportId, CancellationToken ct = default);

    /// <summary>Checks whether the supplied sport identifier refers to an active canonical sport.</summary>
    Task<Result<bool>> IsSportValidAsync(Guid sportId, CancellationToken ct = default);
}

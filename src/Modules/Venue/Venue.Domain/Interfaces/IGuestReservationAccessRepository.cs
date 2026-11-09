using Core.Domain.Abstractions;
using Venue.Domain.Entities;

namespace Venue.Domain.Interfaces;

/// <summary>
/// Repository interface for GuestReservationAccess credentials.
/// </summary>
public interface IGuestReservationAccessRepository : IRepository<GuestReservationAccess, Guid>
{
    /// <summary>
    /// Looks up a guest access credential by its SHA-256 token hash across tenants (unauthenticated entry point).
    /// </summary>
    Task<GuestReservationAccess?> GetByTokenHashAsync(
        string tokenHash,
        CancellationToken ct = default
    );

    /// <summary>
    /// Finds the current unrevoked, unexpired guest access credential for a specific reservation.
    /// </summary>
    Task<GuestReservationAccess?> GetActiveByReservationIdAsync(
        Guid tenantId,
        Guid reservationId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Retrieves all guest access grants (including expired/revoked) for a reservation for audit and operational history.
    /// </summary>
    Task<IReadOnlyList<GuestReservationAccess>> GetAllByReservationIdAsync(
        Guid tenantId,
        Guid reservationId,
        CancellationToken ct = default
    );
}

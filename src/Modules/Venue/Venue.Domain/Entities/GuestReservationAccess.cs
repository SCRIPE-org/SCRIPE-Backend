using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Venue.Domain.Entities;

/// <summary>
/// Sovereign Venue-owned secure guest access grant for a specific reservation.
/// Stores only the cryptographically secure SHA-256 hash of the bearer token — raw tokens
/// are never persisted or logged. Supports explicit expiry, revocation, and action scoping.
/// </summary>
public class GuestReservationAccess : AuditableEntity<Guid>, ITenantAwareEntity, IHasRowVersion
{
    /// <summary>Optional owning tenant identifier.</summary>
    public Guid? TenantId { get; set; }

    /// <summary>Optimistic concurrency row-version token.</summary>
    [Timestamp]
    public byte[] RowVersion { get; set; } = Guid.NewGuid().ToByteArray();

    /// <summary>The reservation this guest credential authorizes access to.</summary>
    public Guid ReservationId { get; set; }

    /// <summary>Hex-encoded SHA-256 hash of the unguessable 256-bit bearer token.</summary>
    [AuditRedacted]
    public string TokenHash { get; set; } = null!;

    /// <summary>UTC timestamp after which this access credential is no longer valid.</summary>
    public DateTime ExpiresAtUtc { get; set; }

    /// <summary>Whether this access credential has been explicitly revoked by an operator or policy.</summary>
    public bool IsRevoked { get; set; }

    /// <summary>UTC timestamp when this credential was revoked, if applicable.</summary>
    public DateTime? RevokedAtUtc { get; set; }

    /// <summary>Optional operator or policy reason for credential revocation.</summary>
    [AuditRedacted]
    public string? RevokedReason { get; set; }

    /// <summary>Comma-separated list of permitted actions (e.g. "View,Cancel").</summary>
    public string AllowedActions { get; set; } = "View,Cancel";

    /// <summary>UTC timestamp of the most recent guest access attempt.</summary>
    public DateTime? LastAccessedAtUtc { get; set; }

    /// <summary>Total number of times this credential was used to access the reservation.</summary>
    public int AccessCount { get; set; }

    /// <summary>True when this credential is active, unrevoked, and within its expiry window.</summary>
    public bool IsValid(DateTime utcNow) => !IsRevoked && ExpiresAtUtc > utcNow;

    /// <summary>Checks whether a specific action is permitted by this guest access credential.</summary>
    public bool CanPerform(string action)
    {
        if (string.IsNullOrWhiteSpace(AllowedActions))
            return false;
        var actions = AllowedActions.Split(
            ',',
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
        );
        return actions.Contains(action, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Records a successful access attempt by the guest.</summary>
    public void RecordAccess(DateTime utcNow)
    {
        LastAccessedAtUtc = utcNow;
        AccessCount++;
    }

    /// <summary>Revokes this credential, immediately invalidating any active guest link.</summary>
    public void Revoke(string? reason, DateTime utcNow)
    {
        IsRevoked = true;
        RevokedAtUtc = utcNow;
        RevokedReason = reason;
    }
}

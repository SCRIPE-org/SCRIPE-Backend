using Core.Application.Common;
using Venue.Domain.Entities;

namespace Venue.Application.Abstractions;

/// <summary>
/// Authoritative domain validator for resource booking slot policies.
/// Ensures booking requests, holds, confirms, reschedules, and availability searches strictly align
/// with the resource's slot duration and start grid.
/// </summary>
public interface IBookingSlotPolicyValidator
{
    /// <summary>
    /// Validates that a requested UTC interval strictly aligns with the resource's configured
    /// <see cref="BookingSlotPolicy"/> (both start grid alignment and slot duration).
    /// If the resource has no slot policy, returns Success (preserving legacy compatibility).
    /// </summary>
    Task<Result> ValidateSlotAsync(
        SchedulableResource resource,
        DateTime startUtc,
        DateTime endUtc,
        CancellationToken ct = default
    );

    /// <summary>
    /// Pure synchronous validation of a UTC interval against a known <see cref="BookingSlotPolicy"/>
    /// and effective timezone identifier.
    /// </summary>
    Result ValidateSlot(
        BookingSlotPolicy? policy,
        string? effectiveTimeZoneId,
        DateTime startUtc,
        DateTime endUtc
    );
}

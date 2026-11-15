using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Scheduling;
using Venue.Application.Abstractions;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Services;

/// <summary>
/// Authoritative domain validator for resource booking slot policies.
/// Ensures booking requests, holds, confirms, reschedules, and availability searches strictly align
/// with the resource's slot duration and start grid.
/// </summary>
public sealed class BookingSlotPolicyValidator : IBookingSlotPolicyValidator
{
    private readonly IAvailabilityCalendarRepository _calendars;
    private readonly IFacilityResourceProfileRepository? _profiles;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="BookingSlotPolicyValidator"/>.
    /// </summary>
    public BookingSlotPolicyValidator(
        IAvailabilityCalendarRepository calendars,
        ILocalizer localizer,
        IFacilityResourceProfileRepository? profiles = null
    )
    {
        _calendars = calendars;
        _l = localizer;
        _profiles = profiles;
    }

    /// <summary>
    /// Validates a requested booking interval against the resource's slot policy and resolved time zone.
    /// </summary>
    public async Task<Result> ValidateSlotAsync(
        SchedulableResource resource,
        DateTime startUtc,
        DateTime endUtc,
        CancellationToken ct = default
    )
    {
        if (resource.SlotPolicy is null)
        {
            return Result.Success();
        }

        string? effectiveTz = resource.SlotPolicy.TimeZoneId;
        if (string.IsNullOrWhiteSpace(effectiveTz))
        {
            var calendar = await _calendars.GetActiveForResourceAsync(resource.Id, startUtc, ct);
            if (calendar is not null && !string.IsNullOrWhiteSpace(calendar.TimeZoneId))
            {
                effectiveTz = calendar.TimeZoneId;
            }
            else if (_profiles is not null)
            {
                var profile = await _profiles.GetByIdAsync(resource.FacilityResourceProfileId, ct);
                if (profile?.OperatingPolicy?.TimeZoneId is not null)
                {
                    effectiveTz = profile.OperatingPolicy.TimeZoneId;
                }
            }
        }

        return ValidateSlot(resource.SlotPolicy, effectiveTz, startUtc, endUtc);
    }

    /// <summary>
    /// Validates a requested booking interval against a booking slot policy in the specified time zone.
    /// </summary>
    public Result ValidateSlot(
        BookingSlotPolicy? policy,
        string? effectiveTimeZoneId,
        DateTime startUtc,
        DateTime endUtc
    )
    {
        if (policy is null)
            return Result.Success();

        var start =
            startUtc.Kind == DateTimeKind.Unspecified
                ? DateTime.SpecifyKind(startUtc, DateTimeKind.Utc)
                : startUtc;
        var end =
            endUtc.Kind == DateTimeKind.Unspecified
                ? DateTime.SpecifyKind(endUtc, DateTimeKind.Utc)
                : endUtc;

        if (start.Kind != DateTimeKind.Utc || end.Kind != DateTimeKind.Utc || end <= start)
        {
            return Error.Validation(ErrorCodes.Range, _l["booking.intervalInvalid"]);
        }

        var duration = end - start;
        var totalMinutes = duration.TotalMinutes;

        // Bounded integer minutes only (no partial seconds or fractional minutes)
        if (
            duration.Seconds != 0
            || duration.Milliseconds != 0
            || Math.Abs(totalMinutes - Math.Round(totalMinutes)) > 0.001
        )
        {
            return Error.Validation(ErrorCodes.Range, _l["booking.slotDurationInvalid"]);
        }

        var durationMinutes = (int)Math.Round(totalMinutes);
        var slotDuration = policy.SlotDurationMinutes > 0 ? policy.SlotDurationMinutes : 60;

        if (!policy.AllowMultiSlot)
        {
            if (durationMinutes != slotDuration)
            {
                return Error.Validation(ErrorCodes.Range, _l["booking.slotDurationInvalid"]);
            }
        }
        else
        {
            if (durationMinutes % slotDuration != 0)
            {
                return Error.Validation(ErrorCodes.Range, _l["booking.slotDurationInvalid"]);
            }
        }

        var tzId = !string.IsNullOrWhiteSpace(policy.TimeZoneId)
            ? policy.TimeZoneId
            : effectiveTimeZoneId;
        if (string.IsNullOrWhiteSpace(tzId))
        {
            return Error.Validation(
                ErrorCodes.InvalidTimezone,
                _l["booking.slotPolicyTimeZoneMissing"]
            );
        }

        var tzResult = TimeZoneContext.Create(tzId);
        if (!tzResult.IsSuccess)
            return tzResult.Error;
        var tz = tzResult.Value;

        var localStart = tz.ToLocal(start);
        if (localStart.Second != 0 || localStart.Millisecond != 0)
        {
            return Error.Validation(ErrorCodes.Range, _l["booking.slotStartUnaligned"]);
        }

        var increment =
            policy.StartIncrementMinutes > 0 ? policy.StartIncrementMinutes : slotDuration;
        var minutesFromMidnight = localStart.Hour * 60 + localStart.Minute;

        if (minutesFromMidnight % increment != 0)
        {
            return Error.Validation(ErrorCodes.Range, _l["booking.slotStartUnaligned"]);
        }

        return Result.Success();
    }
}

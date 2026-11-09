using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Scheduling;
using Venue.Application.Commands;

namespace Venue.Application.Validation;

internal sealed record ValidatedAvailabilityCalendar(
    DateTime EffectiveFromUtc,
    DateTime? EffectiveToUtc,
    IReadOnlyList<AvailabilityWindowInput> NormalizedWindows
);

internal static class AvailabilityCalendarValidation
{
    public static Result<ValidatedAvailabilityCalendar> Validate(
        string timeZoneId,
        DateTime effectiveFrom,
        DateTime? effectiveTo,
        IReadOnlyList<AvailabilityWindowInput> windows,
        int? maximumCapacity,
        ILocalizer l
    )
    {
        var tzResult = TimeZoneContext.Create(timeZoneId);
        if (!tzResult.IsSuccess)
            return tzResult.Error;

        var fromResult = tzResult.Value.ToUtcStartOfLocalDate(DateOnly.FromDateTime(effectiveFrom));
        if (!fromResult.IsSuccess)
            return fromResult.Error;

        DateTime? toUtc = null;
        if (effectiveTo.HasValue)
        {
            var toResult = tzResult.Value.ToUtcStartOfLocalDate(
                DateOnly.FromDateTime(effectiveTo.Value)
            );
            if (!toResult.IsSuccess)
                return toResult.Error;
            toUtc = toResult.Value;
            if (toUtc.Value <= fromResult.Value)
            {
                return Error.Validation(ErrorCodes.Range, l["availability.effectiveRangeInvalid"]);
            }
        }

        if (windows.Count == 0)
        {
            return Error.Validation(ErrorCodes.Range, l["availability.windowsRequired"]);
        }

        var normalizedWindows = new List<AvailabilityWindowInput>(windows.Count);
        foreach (var window in windows)
        {
            var endLocal = window.EndLocal;
            // Interpret 00:00:00 as end-of-day midnight when start is strictly greater than 00:00
            if (endLocal == TimeOnly.MinValue && window.StartLocal > TimeOnly.MinValue)
            {
                endLocal = new TimeOnly(23, 59, 59);
            }

            if (window.StartLocal >= endLocal)
            {
                return Error.Validation(ErrorCodes.Range, l["availability.windowInvalid"]);
            }

            if (
                window.CapacityOverride.HasValue
                && (
                    window.CapacityOverride.Value < 1
                    || (
                        maximumCapacity.HasValue
                        && window.CapacityOverride.Value > maximumCapacity.Value
                    )
                )
            )
            {
                return Error.Validation(
                    ErrorCodes.Range,
                    l["availability.capacityOverrideInvalid"]
                );
            }

            normalizedWindows.Add(window with { EndLocal = endLocal });
        }

        for (var i = 0; i < normalizedWindows.Count; i++)
        {
            for (var j = i + 1; j < normalizedWindows.Count; j++)
            {
                var a = normalizedWindows[i];
                var b = normalizedWindows[j];
                if (
                    a.DayOfWeek == b.DayOfWeek
                    && a.StartLocal < b.EndLocal
                    && b.StartLocal < a.EndLocal
                )
                {
                    return Error.Validation(ErrorCodes.Range, l["availability.windowOverlap"]);
                }
            }
        }

        return Result.Success(
            new ValidatedAvailabilityCalendar(fromResult.Value, toUtc, normalizedWindows)
        );
    }
}

using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Scheduling;
using ResourceSchedulingBooking.Application.Commands;

namespace ResourceSchedulingBooking.Application.Validation;

internal sealed record ValidatedAvailabilityCalendar(
    DateTime EffectiveFromUtc,
    DateTime? EffectiveToUtc);

internal static class AvailabilityCalendarValidation
{
    public static Result<ValidatedAvailabilityCalendar> Validate(
        string timeZoneId,
        DateTime effectiveFrom,
        DateTime? effectiveTo,
        IReadOnlyList<AvailabilityWindowInput> windows,
        int? maximumCapacity,
        ILocalizer l)
    {
        var tzResult = TimeZoneContext.Create(timeZoneId);
        if (!tzResult.IsSuccess) return tzResult.Error;

        var fromResult = tzResult.Value.ToUtcStartOfLocalDate(DateOnly.FromDateTime(effectiveFrom));
        if (!fromResult.IsSuccess) return fromResult.Error;

        DateTime? toUtc = null;
        if (effectiveTo.HasValue)
        {
            var toResult = tzResult.Value.ToUtcStartOfLocalDate(DateOnly.FromDateTime(effectiveTo.Value));
            if (!toResult.IsSuccess) return toResult.Error;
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

        foreach (var window in windows)
        {
            if (window.StartLocal >= window.EndLocal)
            {
                return Error.Validation(ErrorCodes.Range, l["availability.windowInvalid"]);
            }

            if (window.CapacityOverride.HasValue &&
                (window.CapacityOverride.Value < 1 ||
                 (maximumCapacity.HasValue && window.CapacityOverride.Value > maximumCapacity.Value)))
            {
                return Error.Validation(ErrorCodes.Range, l["availability.capacityOverrideInvalid"]);
            }
        }

        for (var i = 0; i < windows.Count; i++)
        {
            for (var j = i + 1; j < windows.Count; j++)
            {
                var a = windows[i];
                var b = windows[j];
                if (a.DayOfWeek == b.DayOfWeek && a.StartLocal < b.EndLocal && b.StartLocal < a.EndLocal)
                {
                    return Error.Validation(ErrorCodes.Range, l["availability.windowOverlap"]);
                }
            }
        }

        return Result.Success(new ValidatedAvailabilityCalendar(fromResult.Value, toUtc));
    }
}

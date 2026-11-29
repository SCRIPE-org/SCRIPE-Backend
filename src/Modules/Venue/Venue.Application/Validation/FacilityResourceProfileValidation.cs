using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Scheduling;
using Venue.Application.Contracts;
using Venue.Application.DTOs;
using Venue.Domain.Entities;

namespace Venue.Application.Validation;

/// <summary>
/// Shared Create/Update validation for a resource profile's operating policy and usage types —
/// kept out of the two command handlers so both apply the exact same rules.
/// </summary>
public static class FacilityResourceProfileValidation
{
    /// <summary>
    /// Builds a validated <see cref="OperatingPolicy"/>, or null when the caller supplied no
    /// timezone (the profile simply has no operating policy configured yet — a valid, incomplete
    /// state in Slice A; the publication checklist is what requires one).
    /// </summary>
    public static Result<OperatingPolicy?> BuildOperatingPolicy(
        string? timeZoneId,
        OperatingDays days,
        TimeOnly? opensAt,
        TimeOnly? closesAt,
        int setupBufferMinutes,
        int cleanupBufferMinutes,
        ILocalizer l
    )
    {
        if (string.IsNullOrWhiteSpace(timeZoneId))
        {
            return Result.Success<OperatingPolicy?>(null);
        }

        var tzResult = TimeZoneContext.Create(timeZoneId);
        if (!tzResult.IsSuccess)
        {
            return tzResult.Error;
        }

        if (!opensAt.HasValue || !closesAt.HasValue)
        {
            return Error.Validation(ErrorCodes.Required, l["operatingPolicy.hoursRequired"]);
        }

        var effectiveClosesAt = closesAt.Value;
        if (effectiveClosesAt == TimeOnly.MinValue && opensAt.Value > TimeOnly.MinValue)
        {
            effectiveClosesAt = new TimeOnly(23, 59, 59);
        }

        if (opensAt.Value >= effectiveClosesAt)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                l["operatingPolicy.opensBeforeCloses"]
            );
        }

        if (setupBufferMinutes < 0 || cleanupBufferMinutes < 0)
        {
            return Error.Validation(ErrorCodes.Range, l["operatingPolicy.negativeBuffer"]);
        }

        if (days == OperatingDays.None)
        {
            return Error.Validation(ErrorCodes.Required, l["operatingPolicy.daysRequired"]);
        }

        return new OperatingPolicy
        {
            TimeZoneId = timeZoneId,
            Days = days,
            OpensAt = opensAt.Value,
            ClosesAt = effectiveClosesAt,
            SetupBufferMinutes = setupBufferMinutes,
            CleanupBufferMinutes = cleanupBufferMinutes,
        };
    }

    /// <summary>Matches FacilityResourceUsageType's owned-collection column sizes exactly (FacilityResourceProfileConfiguration).</summary>
    private const int UsageTypeCodeMaxLength = 50;
    private const int UsageTypeLabelMaxLength = 200;

    /// <summary>
    /// Defense in depth: ASP.NET model binding already rejects an oversized request via
    /// UsageTypeInput's [MaxLength] attributes, but this handler-level check protects any
    /// caller that reaches the command directly (a future non-HTTP caller, a test) from ever
    /// hitting the database's own column-size constraint and surfacing a raw SQL truncation
    /// error instead of a clean validation message. The count cap bounds the owned-collection
    /// insert size against an unbounded payload.
    /// </summary>
    private const int MaxUsageTypesPerProfile = 50;

    /// <summary>
    /// Validates and builds normalized usage-type definitions for a facility resource profile.
    /// </summary>
    public static Result<List<FacilityResourceUsageType>> BuildUsageTypes(
        IReadOnlyList<UsageTypeInput>? inputs,
        ILocalizer l,
        IIdEncryptionService? idEncryption = null
    )
    {
        if (inputs == null || inputs.Count == 0)
        {
            return new List<FacilityResourceUsageType>
            {
                new() { Code = "STANDARD", Label = "Standard Match" },
            };
        }

        if (inputs.Count > MaxUsageTypesPerProfile)
        {
            return Error.Validation(
                ErrorCodes.Range,
                l["operatingPolicy.tooManyUsageTypes", new { max = MaxUsageTypesPerProfile }]
            );
        }

        var seenCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<FacilityResourceUsageType>();

        foreach (var input in inputs)
        {
            if (string.IsNullOrWhiteSpace(input.Code) || string.IsNullOrWhiteSpace(input.Label))
            {
                return Error.Validation(
                    ErrorCodes.Required,
                    l["operatingPolicy.usageTypeCodeAndLabelRequired"]
                );
            }

            if (
                input.Code.Length > UsageTypeCodeMaxLength
                || input.Label.Length > UsageTypeLabelMaxLength
            )
            {
                return Error.Validation(
                    ErrorCodes.MaxLength,
                    l["operatingPolicy.usageTypeTooLong"]
                );
            }

            if (!seenCodes.Add(input.Code))
            {
                return Error.Validation(
                    ErrorCodes.Unique,
                    l["operatingPolicy.usageTypeCodeDuplicated", new { code = input.Code }]
                );
            }

            Guid? sportId = null;
            if (!string.IsNullOrWhiteSpace(input.SportId))
            {
                var decrypted = idEncryption?.TryDecrypt(input.SportId);
                if (decrypted is null || decrypted == Guid.Empty)
                {
                    return Error.Validation(
                        ErrorCodes.InvalidId,
                        l["usageType.invalidSportId"]
                    );
                }

                sportId = decrypted.Value;
            }

            result.Add(
                new FacilityResourceUsageType
                {
                    Code = input.Code,
                    Label = input.Label,
                    SportId = sportId,
                }
            );
        }

        return result;
    }

    /// <summary>
    /// Validates any distinct canonical sport identifiers attached to usage types via <see cref="IVenueSportsContract"/>.
    /// </summary>
    public static async Task<Result> ValidateUsageTypeSportsAsync(
        IEnumerable<FacilityResourceUsageType> usageTypes,
        IVenueSportsContract? sportsContract,
        ILocalizer l,
        CancellationToken ct
    )
    {
        var distinctSportIds = usageTypes
            .Where(u => u.SportId.HasValue)
            .Select(u => u.SportId!.Value)
            .Distinct()
            .ToList();

        if (distinctSportIds.Count == 0)
        {
            return Result.Success();
        }

        if (sportsContract is null)
        {
            return Error.Validation(ErrorCodes.InvalidId, l["usageType.invalidSportId"]);
        }

        foreach (var sportId in distinctSportIds)
        {
            var validResult = await sportsContract.IsSportValidAsync(sportId, ct);
            if (!validResult.IsSuccess)
            {
                return validResult.Error;
            }

            if (!validResult.Value)
            {
                return Error.Validation(ErrorCodes.InvalidId, l["usageType.invalidSportId"]);
            }
        }

        return Result.Success();
    }
}

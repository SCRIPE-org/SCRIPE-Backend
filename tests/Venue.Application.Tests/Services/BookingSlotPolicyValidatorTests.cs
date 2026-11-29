using Core.Application.Localization;
using NSubstitute;
using Venue.Application.Abstractions;
using Venue.Application.Services;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;
using Xunit;

namespace Venue.Application.Tests.Services;

public sealed class BookingSlotPolicyValidatorTests
{
    private readonly IAvailabilityCalendarRepository _calendars =
        Substitute.For<IAvailabilityCalendarRepository>();
    private readonly IFacilityResourceProfileRepository _profiles =
        Substitute.For<IFacilityResourceProfileRepository>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly BookingSlotPolicyValidator _validator;

    public BookingSlotPolicyValidatorTests()
    {
        _l[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.Arg<string>());
        _validator = new BookingSlotPolicyValidator(_calendars, _l, _profiles);
    }

    [Fact]
    public void ValidateSlot_WhenPolicyIsNull_ReturnsSuccess()
    {
        var startUtc = new DateTime(2026, 10, 10, 13, 15, 0, DateTimeKind.Utc);
        var endUtc = new DateTime(2026, 10, 10, 14, 15, 0, DateTimeKind.Utc);

        var result = _validator.ValidateSlot(null, "UTC", startUtc, endUtc);

        Assert.True(result.IsSuccess);
    }

    [Theory]
    [InlineData(13, 0, 14, 0, true)] // 13:00 - 14:00 (aligned) -> PASS
    [InlineData(14, 0, 15, 0, true)] // 14:00 - 15:00 (aligned) -> PASS
    [InlineData(13, 15, 14, 15, false)] // 13:15 - 14:15 (unaligned start) -> FAIL
    [InlineData(13, 30, 14, 30, false)] // 13:30 - 14:30 (unaligned start) -> FAIL
    [InlineData(13, 0, 14, 30, false)] // 13:00 - 14:30 (90 min on 60 min single-slot) -> FAIL
    [InlineData(13, 0, 13, 30, false)] // 13:00 - 13:30 (30 min on 60 min single-slot) -> FAIL
    public void ValidateSlot_SixtyMinuteSlot_EnforcesExactAlignment(
        int startHour,
        int startMin,
        int endHour,
        int endMin,
        bool expectedSuccess
    )
    {
        var policy = new BookingSlotPolicy
        {
            SlotDurationMinutes = 60,
            StartIncrementMinutes = 60,
            TimeZoneId = "UTC",
            AllowMultiSlot = false,
        };

        var startUtc = new DateTime(2026, 10, 10, startHour, startMin, 0, DateTimeKind.Utc);
        var endUtc = new DateTime(2026, 10, 10, endHour, endMin, 0, DateTimeKind.Utc);

        var result = _validator.ValidateSlot(policy, "UTC", startUtc, endUtc);

        Assert.Equal(expectedSuccess, result.IsSuccess);
    }

    [Theory]
    [InlineData(9, 0, 10, 30, true)] // 09:00 - 10:30 (aligned) -> PASS
    [InlineData(10, 30, 12, 0, true)] // 10:30 - 12:00 (aligned) -> PASS
    [InlineData(10, 0, 11, 30, false)] // 10:00 - 11:30 (unaligned start) -> FAIL
    [InlineData(9, 0, 10, 0, false)] // 09:00 - 10:00 (60 min on 90 min policy) -> FAIL
    public void ValidateSlot_NinetyMinuteSlot_EnforcesNinetyMinuteGrid(
        int startHour,
        int startMin,
        int endHour,
        int endMin,
        bool expectedSuccess
    )
    {
        var policy = new BookingSlotPolicy
        {
            SlotDurationMinutes = 90,
            StartIncrementMinutes = 90,
            TimeZoneId = "UTC",
            AllowMultiSlot = false,
        };

        var startUtc = new DateTime(2026, 10, 10, startHour, startMin, 0, DateTimeKind.Utc);
        var endUtc = new DateTime(2026, 10, 10, endHour, endMin, 0, DateTimeKind.Utc);

        var result = _validator.ValidateSlot(policy, "UTC", startUtc, endUtc);

        Assert.Equal(expectedSuccess, result.IsSuccess);
    }

    [Fact]
    public void ValidateSlot_WhenAllowMultiSlotIsTrue_AllowsConsecutiveMultiples()
    {
        var policy = new BookingSlotPolicy
        {
            SlotDurationMinutes = 60,
            StartIncrementMinutes = 60,
            TimeZoneId = "UTC",
            AllowMultiSlot = true,
        };

        // 120 minutes (2 slots) -> PASS
        var startUtc = new DateTime(2026, 10, 10, 13, 0, 0, DateTimeKind.Utc);
        var endUtc = new DateTime(2026, 10, 10, 15, 0, 0, DateTimeKind.Utc);
        var res120 = _validator.ValidateSlot(policy, "UTC", startUtc, endUtc);
        Assert.True(res120.IsSuccess);

        // 90 minutes (not a multiple of 60) -> FAIL
        var endUtc90 = new DateTime(2026, 10, 10, 14, 30, 0, DateTimeKind.Utc);
        var res90 = _validator.ValidateSlot(policy, "UTC", startUtc, endUtc90);
        Assert.False(res90.IsSuccess);
    }

    [Fact]
    public void ValidateSlot_WithNewYorkTimezone_ConvertsUtcToLocalWallClockCorrectly()
    {
        // America/New_York in October (EDT) is UTC-4.
        // Local 13:00-14:00 EDT corresponds to 17:00-18:00 UTC.
        var policy = new BookingSlotPolicy
        {
            SlotDurationMinutes = 60,
            StartIncrementMinutes = 60,
            TimeZoneId = "America/New_York",
            AllowMultiSlot = false,
        };

        var startUtc = new DateTime(2026, 10, 10, 17, 0, 0, DateTimeKind.Utc); // 13:00 EDT
        var endUtc = new DateTime(2026, 10, 10, 18, 0, 0, DateTimeKind.Utc); // 14:00 EDT
        var result = _validator.ValidateSlot(policy, null, startUtc, endUtc);
        Assert.True(result.IsSuccess);

        // 17:15 UTC = 13:15 EDT -> unaligned
        var unalignedStartUtc = new DateTime(2026, 10, 10, 17, 15, 0, DateTimeKind.Utc);
        var unalignedEndUtc = new DateTime(2026, 10, 10, 18, 15, 0, DateTimeKind.Utc);
        var unalignedResult = _validator.ValidateSlot(
            policy,
            null,
            unalignedStartUtc,
            unalignedEndUtc
        );
        Assert.False(unalignedResult.IsSuccess);
    }

    [Fact]
    public void ValidateSlot_WhenKindIsUnspecifiedFromDatabase_NormalizesToUtcWithoutError()
    {
        var policy = new BookingSlotPolicy
        {
            SlotDurationMinutes = 60,
            StartIncrementMinutes = 60,
            TimeZoneId = "UTC",
        };

        // DateTimeKind.Unspecified as read from EF Core database
        var startUnspecified = new DateTime(2026, 10, 10, 13, 0, 0, DateTimeKind.Unspecified);
        var endUnspecified = new DateTime(2026, 10, 10, 14, 0, 0, DateTimeKind.Unspecified);

        var result = _validator.ValidateSlot(policy, "UTC", startUnspecified, endUnspecified);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task ValidateSlotAsync_ResolvesTimezoneFromCalendarWhenPolicyTimeZoneIsNull()
    {
        var resourceId = Guid.NewGuid();
        var resource = new SchedulableResource
        {
            Id = resourceId,
            Name = "Padel 1",
            SlotPolicy = new BookingSlotPolicy
            {
                SlotDurationMinutes = 60,
                StartIncrementMinutes = 60,
                TimeZoneId = null, // No timezone on policy
            },
        };

        var startUtc = new DateTime(2026, 10, 10, 13, 0, 0, DateTimeKind.Utc);
        var endUtc = new DateTime(2026, 10, 10, 14, 0, 0, DateTimeKind.Utc);

        var calendar = new AvailabilityCalendar
        {
            ResourceId = resourceId,
            TimeZoneId = "UTC",
            EffectiveFrom = startUtc,
        };
        _calendars
            .GetActiveForResourceAsync(resourceId, startUtc, Arg.Any<CancellationToken>())
            .Returns(calendar);

        var result = await _validator.ValidateSlotAsync(resource, startUtc, endUtc);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task ValidateSlotAsync_ResolvesTimezoneFromProfileWhenCalendarHasNoTimezone()
    {
        var resourceId = Guid.NewGuid();
        var profileId = Guid.NewGuid();
        var resource = new SchedulableResource
        {
            Id = resourceId,
            FacilityResourceProfileId = profileId,
            Name = "Padel 1",
            SlotPolicy = new BookingSlotPolicy
            {
                SlotDurationMinutes = 60,
                StartIncrementMinutes = 60,
                TimeZoneId = null,
            },
        };

        var startUtc = new DateTime(2026, 10, 10, 13, 0, 0, DateTimeKind.Utc);
        var endUtc = new DateTime(2026, 10, 10, 14, 0, 0, DateTimeKind.Utc);

        _calendars
            .GetActiveForResourceAsync(resourceId, startUtc, Arg.Any<CancellationToken>())
            .Returns((AvailabilityCalendar?)null);

        var profile = new FacilityResourceProfile
        {
            Id = profileId,
            Name = "Padel Profile",
            OperatingPolicy = new OperatingPolicy { TimeZoneId = "UTC" },
        };
        _profiles.GetByIdAsync(profileId, Arg.Any<CancellationToken>()).Returns(profile);

        var result = await _validator.ValidateSlotAsync(resource, startUtc, endUtc);

        Assert.True(result.IsSuccess);
    }
}

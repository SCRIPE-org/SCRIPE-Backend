using Core.Domain.Primitives;
using Venue.Domain.Availability;
using Venue.Domain.Entities;

namespace Venue.Application.Tests.Domain;

/// <summary>
/// Tests the pure Architecture Map §7 precedence chain (calendar → exception → blackout →
/// maintenance) directly, with no database and no mocks — the function under test has no
/// dependencies to mock. Lives in the Application test project because this module has no
/// dedicated Domain.Tests project (matching the repo-wide convention: only Core.Domain has one).
/// </summary>
public sealed class AvailabilityPrecedenceResolverTests
{
    private static readonly Guid ResourceId = Guid.NewGuid();

    // A Monday [09:00, 17:00) UTC request, chosen so DayOfWeek math needs no timezone conversion
    // in these tests (the resolver takes already-resolved local day/time primitives).
    private static readonly DateTime MondayStartUtc = new(2026, 8, 10, 9, 0, 0, DateTimeKind.Utc); // 2026-08-10 is a Monday
    private static readonly DateTime MondayEndUtc = new(2026, 8, 10, 17, 0, 0, DateTimeKind.Utc);
    private static readonly TimeInterval RequestedInterval = new(MondayStartUtc, MondayEndUtc);

    private static AvailabilityWindow Window(DayOfWeek day, int startHour, int endHour) =>
        new()
        {
            Id = Guid.NewGuid(),
            ResourceId = ResourceId,
            AvailabilityCalendarId = Guid.NewGuid(),
            DayOfWeek = day,
            StartLocal = new TimeOnly(startHour, 0),
            EndLocal = new TimeOnly(endHour, 0),
        };

    private static AvailabilityException Exception(
        DateTime startUtc,
        DateTime endUtc,
        AvailabilityExceptionMode mode,
        int priority = 0,
        string reason = "exception"
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            ResourceId = ResourceId,
            StartUtc = startUtc,
            EndUtc = endUtc,
            TimeZoneId = "UTC",
            Mode = mode,
            Reason = reason,
            Priority = priority,
        };

    private static Blackout BlackoutInterval(
        DateTime startUtc,
        DateTime endUtc,
        bool hardBlock,
        string reason = "blackout"
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            ResourceId = ResourceId,
            StartUtc = startUtc,
            EndUtc = endUtc,
            TimeZoneId = "UTC",
            HardBlock = hardBlock,
            Reason = reason,
        };

    private static MaintenanceBlock MaintenanceInterval(
        DateTime startUtc,
        DateTime endUtc,
        bool hardBlock,
        string reason = "maintenance"
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            ResourceId = ResourceId,
            StartUtc = startUtc,
            EndUtc = endUtc,
            TimeZoneId = "UTC",
            HardBlock = hardBlock,
            Reason = reason,
        };

    private static AvailabilityResolution ResolveWith(
        IReadOnlyList<AvailabilityWindow>? windows = null,
        IReadOnlyList<AvailabilityException>? exceptions = null,
        IReadOnlyList<Blackout>? blackouts = null,
        IReadOnlyList<MaintenanceBlock>? maintenanceBlocks = null,
        bool privilegedOverride = false
    ) =>
        AvailabilityPrecedenceResolver.Resolve(
            RequestedInterval,
            DayOfWeek.Monday,
            new TimeOnly(9, 0),
            new TimeOnly(17, 0),
            windows ?? [],
            exceptions ?? [],
            blackouts ?? [],
            maintenanceBlocks ?? [],
            privilegedOverride
        );

    // ── Layer 1: base calendar ──

    [Fact]
    public void Resolve_ShouldReturnOpen_WhenAWindowCoversTheRequestedLocalSpan()
    {
        var resolution = ResolveWith(windows: [Window(DayOfWeek.Monday, 9, 17)]);

        resolution.Decision.Should().Be(AvailabilityDecision.Open);
        resolution.DecidingLayer.Should().Be(AvailabilitySourceLayer.BaseCalendar);
    }

    [Fact]
    public void Resolve_ShouldReturnClosed_WhenNoWindowCoversTheRequestedLocalSpan()
    {
        var resolution = ResolveWith(windows: [Window(DayOfWeek.Tuesday, 9, 17)]);

        resolution.Decision.Should().Be(AvailabilityDecision.Closed);
        resolution.DecidingLayer.Should().Be(AvailabilitySourceLayer.BaseCalendar);
    }

    [Fact]
    public void Resolve_ShouldReturnClosed_WhenNoWindowsExistAtAll()
    {
        var resolution = ResolveWith();

        resolution.Decision.Should().Be(AvailabilityDecision.Closed);
    }

    // ── Layer 2: dated exception overrides the base ──

    [Fact]
    public void Resolve_ShouldLetAnOpeningException_OverrideAClosedBase()
    {
        var resolution = ResolveWith(
            windows: [],
            exceptions:
            [
                Exception(
                    MondayStartUtc,
                    MondayEndUtc,
                    AvailabilityExceptionMode.Open,
                    reason: "special opening"
                ),
            ]
        );

        resolution.Decision.Should().Be(AvailabilityDecision.Open);
        resolution.DecidingLayer.Should().Be(AvailabilitySourceLayer.Exception);
        resolution.Reason.Should().Be("special opening");
    }

    [Fact]
    public void Resolve_ShouldLetAClosingException_OverrideAnOpenBase()
    {
        var resolution = ResolveWith(
            windows: [Window(DayOfWeek.Monday, 9, 17)],
            exceptions:
            [
                Exception(
                    MondayStartUtc,
                    MondayEndUtc,
                    AvailabilityExceptionMode.Closed,
                    reason: "holiday"
                ),
            ]
        );

        resolution.Decision.Should().Be(AvailabilityDecision.Closed);
        resolution.DecidingLayer.Should().Be(AvailabilitySourceLayer.Exception);
        resolution.Reason.Should().Be("holiday");
    }

    [Fact]
    public void Resolve_ShouldIgnoreANonOverlappingException()
    {
        var earlierDay = MondayStartUtc.AddDays(-1);
        var resolution = ResolveWith(
            windows: [Window(DayOfWeek.Monday, 9, 17)],
            exceptions:
            [
                Exception(earlierDay, earlierDay.AddHours(1), AvailabilityExceptionMode.Closed),
            ]
        );

        resolution.Decision.Should().Be(AvailabilityDecision.Open);
        resolution.DecidingLayer.Should().Be(AvailabilitySourceLayer.BaseCalendar);
    }

    [Fact]
    public void Resolve_ShouldPickTheHighestPriorityException_WhenSeveralOverlap()
    {
        var low = Exception(
            MondayStartUtc,
            MondayEndUtc,
            AvailabilityExceptionMode.Open,
            priority: 1,
            reason: "low"
        );
        var high = Exception(
            MondayStartUtc,
            MondayEndUtc,
            AvailabilityExceptionMode.Closed,
            priority: 5,
            reason: "high"
        );

        var resolution = ResolveWith(exceptions: [low, high]);

        resolution.Decision.Should().Be(AvailabilityDecision.Closed);
        resolution.Reason.Should().Be("high");
    }

    [Fact]
    public void Resolve_ShouldTreatTouchingIntervals_AsNotOverlapping()
    {
        // Exception ends exactly when the request starts — half-open semantics: no overlap.
        var touching = Exception(
            MondayStartUtc.AddHours(-2),
            MondayStartUtc,
            AvailabilityExceptionMode.Open,
            reason: "should not apply"
        );

        var resolution = ResolveWith(windows: [], exceptions: [touching]);

        resolution.Decision.Should().Be(AvailabilityDecision.Closed);
        resolution.DecidingLayer.Should().Be(AvailabilitySourceLayer.BaseCalendar);
    }

    // ── Layer 3/4: blackout and maintenance block regardless of the exception ──

    [Fact]
    public void Resolve_ShouldClose_WhenASoftBlackoutOverlaps_EvenThoughAnExceptionSaysOpen()
    {
        var resolution = ResolveWith(
            exceptions: [Exception(MondayStartUtc, MondayEndUtc, AvailabilityExceptionMode.Open)],
            blackouts:
            [
                BlackoutInterval(
                    MondayStartUtc,
                    MondayEndUtc,
                    hardBlock: false,
                    reason: "soft closure"
                ),
            ]
        );

        resolution.Decision.Should().Be(AvailabilityDecision.Closed);
        resolution.DecidingLayer.Should().Be(AvailabilitySourceLayer.Blackout);
        resolution.Reason.Should().Be("soft closure");
        resolution.HardBlockEncountered.Should().BeFalse();
        resolution.HardBlockOverridden.Should().BeFalse();
    }

    /// <summary>Test Matrix §3 item #11: a hard block cannot be overridden by an opening exception.</summary>
    [Fact]
    public void Resolve_ShouldNotAllowAnOpeningException_ToOverrideAHardBlockBlackout()
    {
        var resolution = ResolveWith(
            exceptions:
            [
                Exception(
                    MondayStartUtc,
                    MondayEndUtc,
                    AvailabilityExceptionMode.Open,
                    reason: "operator tried to open"
                ),
            ],
            blackouts:
            [
                BlackoutInterval(
                    MondayStartUtc,
                    MondayEndUtc,
                    hardBlock: true,
                    reason: "structural safety closure"
                ),
            ]
        );

        resolution.Decision.Should().Be(AvailabilityDecision.Closed);
        resolution.DecidingLayer.Should().Be(AvailabilitySourceLayer.Blackout);
        resolution.Reason.Should().Be("structural safety closure");
        resolution.HardBlockEncountered.Should().BeTrue();
        resolution.HardBlockOverridden.Should().BeFalse();
    }

    [Fact]
    public void Resolve_ShouldAllowAHardBlockBlackout_ToBeBypassed_WithAnExplicitPrivilegedOverride()
    {
        var resolution = ResolveWith(
            exceptions:
            [
                Exception(
                    MondayStartUtc,
                    MondayEndUtc,
                    AvailabilityExceptionMode.Open,
                    reason: "opening"
                ),
            ],
            blackouts:
            [
                BlackoutInterval(
                    MondayStartUtc,
                    MondayEndUtc,
                    hardBlock: true,
                    reason: "structural safety closure"
                ),
            ],
            privilegedOverride: true
        );

        resolution.Decision.Should().Be(AvailabilityDecision.Open);
        resolution.DecidingLayer.Should().Be(AvailabilitySourceLayer.Exception);
        resolution.HardBlockEncountered.Should().BeTrue();
        resolution.HardBlockOverridden.Should().BeTrue();
    }

    [Fact]
    public void Resolve_ShouldNotAllowAnOpeningException_ToOverrideAHardBlockMaintenanceBlock()
    {
        var resolution = ResolveWith(
            exceptions: [Exception(MondayStartUtc, MondayEndUtc, AvailabilityExceptionMode.Open)],
            maintenanceBlocks:
            [
                MaintenanceInterval(
                    MondayStartUtc,
                    MondayEndUtc,
                    hardBlock: true,
                    reason: "resurfacing works"
                ),
            ]
        );

        resolution.Decision.Should().Be(AvailabilityDecision.Closed);
        resolution.DecidingLayer.Should().Be(AvailabilitySourceLayer.Maintenance);
        resolution.Reason.Should().Be("resurfacing works");
    }

    [Fact]
    public void Resolve_ShouldIgnoreNonOverlappingBlackoutsAndMaintenanceBlocks()
    {
        var elsewhere = MondayStartUtc.AddDays(3);
        var resolution = ResolveWith(
            windows: [Window(DayOfWeek.Monday, 9, 17)],
            blackouts: [BlackoutInterval(elsewhere, elsewhere.AddHours(1), hardBlock: true)],
            maintenanceBlocks:
            [
                MaintenanceInterval(elsewhere, elsewhere.AddHours(1), hardBlock: true),
            ]
        );

        resolution.Decision.Should().Be(AvailabilityDecision.Open);
        resolution.DecidingLayer.Should().Be(AvailabilitySourceLayer.BaseCalendar);
    }

    /// <summary>Test Matrix §3 item #12: full chain order, one layer at a time overriding the last.</summary>
    [Fact]
    public void Resolve_ShouldApplyAllFourLayers_InOrder_WhenAllFourAreInPlay()
    {
        // Base: closed (no window). Exception: opens it. Maintenance (soft): closes it again.
        // Blackout never overlaps, so it must not be the deciding layer.
        var elsewhere = MondayStartUtc.AddDays(3);
        var resolution = ResolveWith(
            windows: [],
            exceptions:
            [
                Exception(
                    MondayStartUtc,
                    MondayEndUtc,
                    AvailabilityExceptionMode.Open,
                    reason: "opened for a one-off event"
                ),
            ],
            blackouts: [BlackoutInterval(elsewhere, elsewhere.AddHours(1), hardBlock: false)],
            maintenanceBlocks:
            [
                MaintenanceInterval(
                    MondayStartUtc,
                    MondayEndUtc,
                    hardBlock: false,
                    reason: "late cleaning crew"
                ),
            ]
        );

        resolution.Decision.Should().Be(AvailabilityDecision.Closed);
        resolution.DecidingLayer.Should().Be(AvailabilitySourceLayer.Maintenance);
        resolution.Reason.Should().Be("late cleaning crew");
    }

    [Fact]
    public void Resolve_ShouldRemainClosed_WhenOpeningExceptionCoversOnlyPartOfClosedRequest()
    {
        var resolution = AvailabilityPrecedenceResolver.Resolve(
            RequestedInterval,
            [],
            [Exception(MondayStartUtc, MondayStartUtc.AddHours(1), AvailabilityExceptionMode.Open)],
            [],
            []
        );

        resolution.Decision.Should().Be(AvailabilityDecision.Closed);
        resolution.DecidingLayer.Should().Be(AvailabilitySourceLayer.BaseCalendar);
    }

    [Fact]
    public void Resolve_ShouldCloseWholeRequest_WhenClosingExceptionCoversOnlyPartOfOpenRequest()
    {
        var resolution = AvailabilityPrecedenceResolver.Resolve(
            RequestedInterval,
            [RequestedInterval],
            [
                Exception(
                    MondayStartUtc.AddHours(2),
                    MondayStartUtc.AddHours(3),
                    AvailabilityExceptionMode.Closed
                ),
            ],
            [],
            []
        );

        resolution.Decision.Should().Be(AvailabilityDecision.Closed);
        resolution.DecidingLayer.Should().Be(AvailabilitySourceLayer.Exception);
    }

    [Fact]
    public void Resolve_PartialClosingException_ClosesOnlyItsCoveredSegment()
    {
        var full = new TimeInterval(MondayStartUtc, MondayStartUtc.AddHours(3));
        var closing = Exception(
            MondayStartUtc.AddHours(1),
            MondayStartUtc.AddHours(2),
            AvailabilityExceptionMode.Closed,
            reason: "private event"
        );

        var before = AvailabilityPrecedenceResolver.Resolve(
            new TimeInterval(MondayStartUtc, MondayStartUtc.AddHours(1)),
            [full],
            [closing],
            [],
            []
        );
        var covered = AvailabilityPrecedenceResolver.Resolve(
            new TimeInterval(MondayStartUtc.AddHours(1), MondayStartUtc.AddHours(2)),
            [full],
            [closing],
            [],
            []
        );
        var after = AvailabilityPrecedenceResolver.Resolve(
            new TimeInterval(MondayStartUtc.AddHours(2), MondayStartUtc.AddHours(3)),
            [full],
            [closing],
            [],
            []
        );

        before.Decision.Should().Be(AvailabilityDecision.Open);
        covered.Decision.Should().Be(AvailabilityDecision.Closed);
        covered.DecidingLayer.Should().Be(AvailabilitySourceLayer.Exception);
        after.Decision.Should().Be(AvailabilityDecision.Open);
    }

    [Fact]
    public void Resolve_ShouldRemainClosed_WhenBaseWindowsLeaveAGap()
    {
        var requested = new TimeInterval(MondayStartUtc, MondayStartUtc.AddHours(3));
        var baseIntervals = new[]
        {
            new TimeInterval(MondayStartUtc, MondayStartUtc.AddHours(1)),
            new TimeInterval(MondayStartUtc.AddHours(2), MondayStartUtc.AddHours(3)),
        };

        var resolution = AvailabilityPrecedenceResolver.Resolve(
            requested,
            baseIntervals,
            [],
            [],
            []
        );

        resolution.Decision.Should().Be(AvailabilityDecision.Closed);
        resolution.DecidingLayer.Should().Be(AvailabilitySourceLayer.BaseCalendar);
    }

    [Fact]
    public void Resolve_ShouldOpen_WhenAnExceptionExactlyFillsTheGapBetweenBaseWindows()
    {
        var requested = new TimeInterval(MondayStartUtc, MondayStartUtc.AddHours(3));
        var baseIntervals = new[]
        {
            new TimeInterval(MondayStartUtc, MondayStartUtc.AddHours(1)),
            new TimeInterval(MondayStartUtc.AddHours(2), MondayStartUtc.AddHours(3)),
        };
        var gapOpening = Exception(
            MondayStartUtc.AddHours(1),
            MondayStartUtc.AddHours(2),
            AvailabilityExceptionMode.Open,
            reason: "gap opening"
        );

        var resolution = AvailabilityPrecedenceResolver.Resolve(
            requested,
            baseIntervals,
            [gapOpening],
            [],
            []
        );

        resolution.Decision.Should().Be(AvailabilityDecision.Open);
        resolution.DecidingLayer.Should().Be(AvailabilitySourceLayer.Exception);
    }

    [Fact]
    public void Resolve_ShouldRemainClosed_WhenAnOpeningExceptionFillsOnlyPartOfABaseGap()
    {
        var requested = new TimeInterval(MondayStartUtc, MondayStartUtc.AddHours(3));
        var baseIntervals = new[]
        {
            new TimeInterval(MondayStartUtc, MondayStartUtc.AddHours(1)),
            new TimeInterval(MondayStartUtc.AddHours(2), MondayStartUtc.AddHours(3)),
        };
        var partialGapOpening = Exception(
            MondayStartUtc.AddHours(1),
            MondayStartUtc.AddMinutes(90),
            AvailabilityExceptionMode.Open
        );

        var resolution = AvailabilityPrecedenceResolver.Resolve(
            requested,
            baseIntervals,
            [partialGapOpening],
            [],
            []
        );

        resolution.Decision.Should().Be(AvailabilityDecision.Closed);
        resolution.DecidingLayer.Should().Be(AvailabilitySourceLayer.BaseCalendar);
    }

    [Fact]
    public void Resolve_ShouldPartitionAllLayerBoundaries_AndChooseStrongestClosedLayer()
    {
        var requested = new TimeInterval(MondayStartUtc, MondayStartUtc.AddHours(5));
        var closing = Exception(
            MondayStartUtc.AddHours(1),
            MondayStartUtc.AddHours(4),
            AvailabilityExceptionMode.Closed,
            reason: "exception closure"
        );
        var blackout = BlackoutInterval(
            MondayStartUtc.AddHours(2),
            MondayStartUtc.AddHours(3),
            hardBlock: false,
            reason: "blackout closure"
        );
        var maintenance = MaintenanceInterval(
            MondayStartUtc.AddHours(3),
            MondayStartUtc.AddMinutes(210),
            hardBlock: false,
            reason: "maintenance closure"
        );

        var resolution = AvailabilityPrecedenceResolver.Resolve(
            requested,
            [requested],
            [closing],
            [blackout],
            [maintenance]
        );

        resolution.Decision.Should().Be(AvailabilityDecision.Closed);
        resolution.DecidingLayer.Should().Be(AvailabilitySourceLayer.Maintenance);
        resolution.Reason.Should().Be("maintenance closure");
    }

    [Fact]
    public void Resolve_ShouldIgnoreAClosingLayerStartingExactlyAtRequestedEnd()
    {
        var closingAfter = Exception(
            MondayEndUtc,
            MondayEndUtc.AddHours(1),
            AvailabilityExceptionMode.Closed
        );

        var resolution = AvailabilityPrecedenceResolver.Resolve(
            RequestedInterval,
            [RequestedInterval],
            [closingAfter],
            [],
            []
        );

        resolution.Decision.Should().Be(AvailabilityDecision.Open);
        resolution.DecidingLayer.Should().Be(AvailabilitySourceLayer.BaseCalendar);
    }
}

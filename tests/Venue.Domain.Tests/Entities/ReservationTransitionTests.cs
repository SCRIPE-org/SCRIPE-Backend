using AwesomeAssertions;
using Venue.Domain.Entities;

namespace Venue.Domain.Tests.Entities;

/// <summary>
/// VEN-05. The <see cref="Reservation"/> aggregate's own lifecycle guard — the behavioural half of
/// <see cref="ReservationLifecycleTests"/>, which covers the matrix as data.
///
/// These tests exist because the matrix being correct is worth nothing if the aggregate still lets
/// callers assign <c>Status</c> around it. Before VEN-05 the property was a public auto-property and
/// every handler wrote to it directly; the tests here pin the replacement contract: legality is
/// decided in one place, illegal transitions throw rather than silently corrupt, and no path back to
/// unguarded assignment survives.
///
/// Arrangement walks the machine with <see cref="Reservation.TransitionTo"/> rather than assigning a
/// status, because assignment is exactly what this work package removes. Every state is reachable
/// from Draft (asserted in <see cref="ReservationLifecycleTests.EveryStatus_IsReachableFromDraft"/>),
/// so the walk is always available and it exercises the guard on the way in.
/// </summary>
public sealed class ReservationTransitionTests
{
    /// <summary>
    /// Shortest legal path from Draft to each state, per D-01. Kept explicit rather than computed:
    /// a search would silently re-route if an edge were wrongly added, and the arrangement would
    /// then hide the very defect the assertion is looking for.
    /// </summary>
    private static readonly Dictionary<ReservationStatus, ReservationStatus[]> PathFromDraft = new()
    {
        [ReservationStatus.Draft] = [],
        [ReservationStatus.Requested] = [ReservationStatus.Requested],
        [ReservationStatus.Held] = [ReservationStatus.Held],
        [ReservationStatus.PendingApproval] =
        [
            ReservationStatus.Held,
            ReservationStatus.PendingApproval,
        ],
        [ReservationStatus.Confirmed] = [ReservationStatus.Held, ReservationStatus.Confirmed],
        [ReservationStatus.CheckedIn] =
        [
            ReservationStatus.Held,
            ReservationStatus.Confirmed,
            ReservationStatus.CheckedIn,
        ],
        [ReservationStatus.Completed] =
        [
            ReservationStatus.Held,
            ReservationStatus.Confirmed,
            ReservationStatus.CheckedIn,
            ReservationStatus.Completed,
        ],
        [ReservationStatus.PartiallyFulfilled] =
        [
            ReservationStatus.Held,
            ReservationStatus.Confirmed,
            ReservationStatus.PartiallyFulfilled,
        ],
        [ReservationStatus.NoShow] =
        [
            ReservationStatus.Held,
            ReservationStatus.Confirmed,
            ReservationStatus.NoShow,
        ],
        [ReservationStatus.Cancelled] = [ReservationStatus.Cancelled],
        [ReservationStatus.Rejected] = [ReservationStatus.Requested, ReservationStatus.Rejected],
        [ReservationStatus.Expired] = [ReservationStatus.Held, ReservationStatus.Expired],
    };

    private static Reservation InState(ReservationStatus status)
    {
        var reservation = new Reservation();

        foreach (var step in PathFromDraft[status])
        {
            reservation.TransitionTo(step);
        }

        reservation
            .Status.Should()
            .Be(status, "arrangement must actually reach the state under test");
        return reservation;
    }

    [Fact]
    public void NewReservation_StartsInDraft()
    {
        // T01. CreateBookingDraftCommandHandler relies on this default rather than assigning it.
        new Reservation()
            .Status.Should()
            .Be(ReservationStatus.Draft);
    }

    [Fact]
    public void Status_HasNoPublicSetter()
    {
        // The structural half of "protect handlers from direct mutation" (VEN-05 goal 5). Without
        // this, every other test here can pass while a handler bypasses the guard entirely, so it is
        // asserted rather than left to review. Reflection is the only way to state it as a test —
        // a direct assignment would simply fail to compile.
        var setter = typeof(Reservation).GetProperty(nameof(Reservation.Status))!.SetMethod;

        setter.Should().NotBeNull("EF Core still needs to materialise the column");
        setter!.IsPublic.Should().BeFalse("status may only change through TransitionTo");
    }

    [Theory]
    [InlineData(ReservationStatus.Draft, ReservationStatus.Requested)] // T02
    [InlineData(ReservationStatus.Requested, ReservationStatus.Held)] // T03
    [InlineData(ReservationStatus.Draft, ReservationStatus.Held)] // T04 walk-in fast path
    [InlineData(ReservationStatus.Held, ReservationStatus.Expired)] // T08
    [InlineData(ReservationStatus.Held, ReservationStatus.Confirmed)] // T06
    [InlineData(ReservationStatus.Confirmed, ReservationStatus.CheckedIn)] // T09
    [InlineData(ReservationStatus.CheckedIn, ReservationStatus.Completed)] // T10
    [InlineData(ReservationStatus.NoShow, ReservationStatus.CheckedIn)] // T16
    public void TransitionTo_AppliesLegalTransition(ReservationStatus from, ReservationStatus to)
    {
        var reservation = InState(from);

        reservation.TransitionTo(to);

        reservation.Status.Should().Be(to);
    }

    [Theory]
    [InlineData(ReservationStatus.Held, ReservationStatus.Draft)]
    [InlineData(ReservationStatus.Held, ReservationStatus.Requested)]
    [InlineData(ReservationStatus.Confirmed, ReservationStatus.Held)]
    [InlineData(ReservationStatus.CheckedIn, ReservationStatus.Confirmed)]
    [InlineData(ReservationStatus.Draft, ReservationStatus.Confirmed)]
    [InlineData(ReservationStatus.Draft, ReservationStatus.CheckedIn)]
    [InlineData(ReservationStatus.Requested, ReservationStatus.Expired)]
    public void TransitionTo_RejectsIllegalTransition(ReservationStatus from, ReservationStatus to)
    {
        var reservation = InState(from);

        var act = () => reservation.TransitionTo(to);

        act.Should().Throw<InvalidOperationException>();
        reservation.Status.Should().Be(from, "a rejected transition must not partially apply");
    }

    [Theory]
    [InlineData(ReservationStatus.Completed)]
    [InlineData(ReservationStatus.Cancelled)]
    [InlineData(ReservationStatus.Rejected)]
    [InlineData(ReservationStatus.Expired)]
    [InlineData(ReservationStatus.PartiallyFulfilled)]
    public void TransitionTo_FromTerminalState_AlwaysThrows(ReservationStatus terminal)
    {
        foreach (var target in Enum.GetValues<ReservationStatus>())
        {
            var reservation = InState(terminal);

            var act = () => reservation.TransitionTo(target);

            act.Should()
                .Throw<InvalidOperationException>(
                    $"{terminal} is terminal, so {target} is unreachable"
                );
            reservation.Status.Should().Be(terminal);
        }
    }

    [Fact]
    public void TransitionTo_ToSameStatus_Throws()
    {
        // A no-op transition must not read as success — see the T14/T15 decision.
        var reservation = InState(ReservationStatus.Held);

        var act = () => reservation.TransitionTo(ReservationStatus.Held);

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void TransitionTo_ErrorMessage_NamesBothStates()
    {
        // The exception reaches an operator through a log line, not a UI string. "Cannot transition"
        // alone forces a debugging session; the two states make the illegal edge self-describing.
        var reservation = InState(ReservationStatus.Confirmed);

        var act = () => reservation.TransitionTo(ReservationStatus.Held);

        act.Should()
            .Throw<InvalidOperationException>()
            .Which.Message.Should()
            .Contain(nameof(ReservationStatus.Confirmed))
            .And.Contain(nameof(ReservationStatus.Held));
    }

    [Theory]
    [InlineData(ReservationStatus.Draft, ReservationStatus.Requested, true)]
    [InlineData(ReservationStatus.Draft, ReservationStatus.Confirmed, false)]
    [InlineData(ReservationStatus.Held, ReservationStatus.Expired, true)]
    [InlineData(ReservationStatus.Completed, ReservationStatus.CheckedIn, false)]
    public void CanTransitionTo_AgreesWithTransitionTo(
        ReservationStatus from,
        ReservationStatus to,
        bool allowed
    )
    {
        // Handlers branch on CanTransitionTo to return a localised Result, then call TransitionTo.
        // If the two ever disagreed, a handler would report success and then throw, so the agreement
        // is asserted directly rather than assumed from shared implementation.
        var reservation = InState(from);

        reservation.CanTransitionTo(to).Should().Be(allowed);

        var act = () => reservation.TransitionTo(to);
        if (allowed)
        {
            act.Should().NotThrow();
        }
        else
        {
            act.Should().Throw<InvalidOperationException>();
        }
    }

    [Fact]
    public void CanTransitionTo_DoesNotMutate()
    {
        var reservation = InState(ReservationStatus.Held);

        reservation.CanTransitionTo(ReservationStatus.Confirmed);
        reservation.CanTransitionTo(ReservationStatus.Draft);

        reservation.Status.Should().Be(ReservationStatus.Held);
    }

    [Theory]
    [InlineData(ReservationStatus.Draft, false)]
    [InlineData(ReservationStatus.Held, false)]
    [InlineData(ReservationStatus.Confirmed, false)]
    [InlineData(ReservationStatus.CheckedIn, false)]
    [InlineData(ReservationStatus.NoShow, false)]
    [InlineData(ReservationStatus.Completed, true)]
    [InlineData(ReservationStatus.Cancelled, true)]
    [InlineData(ReservationStatus.Expired, true)]
    public void IsTerminal_ReflectsDecisionRegister(ReservationStatus status, bool expected)
    {
        // NoShow and CheckedIn are "semi-terminal" in D-01's prose — they have outbound edges
        // (T16 / T10-T11-T17), so the aggregate must not treat them as closed.
        InState(status).IsTerminal.Should().Be(expected);
    }
}

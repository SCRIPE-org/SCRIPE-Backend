using AwesomeAssertions;
using Venue.Domain.Entities;

namespace Venue.Domain.Tests.Entities;

/// <summary>
/// VEN-05. The Reservation lifecycle matrix, asserted against Decision Register D-01 (Wave 2B,
/// rows T01-T17 plus the terminal/reversible/semi-terminal summary).
///
/// <see cref="Expected"/> below is transcribed directly from D-01's table rather than derived from
/// <see cref="ReservationLifecycle"/>, so these tests fail if the implementation and the register
/// ever disagree. Asserting it as a full 12x12 sweep (<see cref="Matrix_MatchesDecisionRegister"/>)
/// rather than a handful of spot cases is deliberate: a transition map's dangerous defect is an
/// extra edge nobody thought to look for, and only exhaustive coverage of the false cells catches
/// that. The named tests that follow are not redundant with the sweep — they pin the specific rules
/// D-01 states in prose, so a regression reports itself as "Confirmed went back to Held" rather
/// than as one anonymous cell in a 144-pair table.
/// </summary>
public sealed class ReservationLifecycleTests
{
    /// <summary>
    /// D-01's transition table, by source state. T14/T15 (Reschedule/ChangeResource) are
    /// deliberately absent: the register lists them as Confirmed -> Confirmed, but they mutate
    /// interval/resource data and leave status untouched, so they are not lifecycle transitions and
    /// must not be expressible through the guard. See <see cref="Confirmed_HasNoSelfTransition"/>.
    /// </summary>
    private static readonly Dictionary<ReservationStatus, ReservationStatus[]> Expected = new()
    {
        [ReservationStatus.Draft] =
        [
            ReservationStatus.Requested,
            ReservationStatus.Held,
            ReservationStatus.Cancelled,
        ],
        [ReservationStatus.Requested] =
        [
            ReservationStatus.Held,
            ReservationStatus.Rejected,
            ReservationStatus.Cancelled,
        ],
        [ReservationStatus.Held] =
        [
            ReservationStatus.PendingApproval,
            ReservationStatus.Confirmed,
            ReservationStatus.Rejected,
            ReservationStatus.Expired,
            ReservationStatus.Cancelled,
        ],
        [ReservationStatus.PendingApproval] =
        [
            ReservationStatus.Confirmed,
            ReservationStatus.Rejected,
            ReservationStatus.Cancelled,
        ],
        [ReservationStatus.Confirmed] =
        [
            ReservationStatus.CheckedIn,
            ReservationStatus.PartiallyFulfilled,
            ReservationStatus.NoShow,
            ReservationStatus.Cancelled,
        ],
        [ReservationStatus.CheckedIn] =
        [
            ReservationStatus.Completed,
            ReservationStatus.PartiallyFulfilled,
            ReservationStatus.Cancelled,
        ],
        [ReservationStatus.NoShow] = [ReservationStatus.CheckedIn],
        [ReservationStatus.Completed] = [],
        [ReservationStatus.PartiallyFulfilled] = [],
        [ReservationStatus.Cancelled] = [],
        [ReservationStatus.Rejected] = [],
        [ReservationStatus.Expired] = [],
    };

    private static readonly ReservationStatus[] AllStatuses = Enum.GetValues<ReservationStatus>();

    /// <summary>D-01: "Terminal states: Rejected, Expired, Cancelled, Completed, PartiallyFulfilled."</summary>
    private static readonly ReservationStatus[] TerminalStatuses =
    [
        ReservationStatus.Rejected,
        ReservationStatus.Expired,
        ReservationStatus.Cancelled,
        ReservationStatus.Completed,
        ReservationStatus.PartiallyFulfilled,
    ];

    [Fact]
    public void Matrix_MatchesDecisionRegister()
    {
        // Every ordered pair, not just the allowed ones — the false cells are the point. Collected
        // and reported together so one run names every divergence rather than the first.
        var mismatches = new List<string>();

        foreach (var from in AllStatuses)
        {
            foreach (var to in AllStatuses)
            {
                var expected = Expected[from].Contains(to);
                var actual = ReservationLifecycle.IsAllowed(from, to);

                if (expected != actual)
                {
                    mismatches.Add($"{from} -> {to}: expected {expected}, got {actual}");
                }
            }
        }

        mismatches.Should().BeEmpty();
    }

    [Fact]
    public void EveryStatus_HasAnEntryInTheMap()
    {
        // Guards enum growth: adding a 13th ReservationStatus without deciding its outbound edges
        // must fail here rather than silently behaving as a terminal state.
        foreach (var status in AllStatuses)
        {
            ReservationLifecycle.AllowedFrom(status).Should().NotBeNull($"{status} must be mapped");
        }
    }

    [Theory]
    [InlineData(ReservationStatus.Rejected)]
    [InlineData(ReservationStatus.Expired)]
    [InlineData(ReservationStatus.Cancelled)]
    [InlineData(ReservationStatus.Completed)]
    [InlineData(ReservationStatus.PartiallyFulfilled)]
    public void TerminalStates_HaveNoOutboundTransitions(ReservationStatus terminal)
    {
        ReservationLifecycle.AllowedFrom(terminal).Should().BeEmpty();
        ReservationLifecycle.IsTerminal(terminal).Should().BeTrue();
    }

    [Fact]
    public void NonTerminalStates_AreNotReportedTerminal()
    {
        foreach (var status in AllStatuses.Except(TerminalStatuses))
        {
            ReservationLifecycle
                .IsTerminal(status)
                .Should()
                .BeFalse($"{status} is not terminal per D-01");
        }
    }

    [Fact]
    public void NoStatus_TransitionsToItself()
    {
        // Covers the T14/T15 decision as a general rule: a "transition" that does not change the
        // status is not a transition, and permitting one would let a double-confirm read as success.
        foreach (var status in AllStatuses)
        {
            ReservationLifecycle
                .IsAllowed(status, status)
                .Should()
                .BeFalse($"{status} must not self-loop");
        }
    }

    [Fact]
    public void Confirmed_HasNoSelfTransition()
    {
        // The specific case behind the general rule above: D-01 lists T14/T15 as Confirmed ->
        // Confirmed, and this pins the decision to model them as data mutations instead.
        ReservationLifecycle
            .IsAllowed(ReservationStatus.Confirmed, ReservationStatus.Confirmed)
            .Should()
            .BeFalse();
    }

    [Fact]
    public void Confirmed_NeverReturnsToHeld()
    {
        // D-01 footnote 1: "Confirmed is reversible only via Cancelled (T13) or Rescheduled (T14)
        // — never back to Held."
        ReservationLifecycle
            .IsAllowed(ReservationStatus.Confirmed, ReservationStatus.Held)
            .Should()
            .BeFalse();
    }

    [Fact]
    public void CheckedIn_ExitsOnlyToCompletedPartiallyFulfilledOrCancelled()
    {
        // D-01 footnote 2, plus the 2026-07-27 amendment removing generic CheckedIn -> Cancelled:
        // the Cancelled edge here is T17 (separately authorized), never the ordinary T13 path.
        // Authorization for that distinction is the command's job; the matrix only says the edge exists.
        ReservationLifecycle
            .AllowedFrom(ReservationStatus.CheckedIn)
            .Should()
            .BeEquivalentTo(
                new[]
                {
                    ReservationStatus.Completed,
                    ReservationStatus.PartiallyFulfilled,
                    ReservationStatus.Cancelled,
                }
            );
    }

    [Fact]
    public void NoShow_IsCorrectableOnlyToCheckedIn()
    {
        // D-01 footnote 3.
        ReservationLifecycle
            .AllowedFrom(ReservationStatus.NoShow)
            .Should()
            .BeEquivalentTo(new[] { ReservationStatus.CheckedIn });
    }

    [Theory]
    // Backward edges that must never exist, stated explicitly so a regression names itself.
    [InlineData(ReservationStatus.Requested, ReservationStatus.Draft)]
    [InlineData(ReservationStatus.Held, ReservationStatus.Draft)]
    [InlineData(ReservationStatus.Held, ReservationStatus.Requested)]
    [InlineData(ReservationStatus.PendingApproval, ReservationStatus.Held)]
    [InlineData(ReservationStatus.Confirmed, ReservationStatus.Requested)]
    [InlineData(ReservationStatus.Confirmed, ReservationStatus.PendingApproval)]
    [InlineData(ReservationStatus.CheckedIn, ReservationStatus.Confirmed)]
    [InlineData(ReservationStatus.Completed, ReservationStatus.CheckedIn)]
    [InlineData(ReservationStatus.Cancelled, ReservationStatus.Draft)]
    [InlineData(ReservationStatus.Expired, ReservationStatus.Held)]
    [InlineData(ReservationStatus.Rejected, ReservationStatus.Requested)]
    public void BackwardTransitions_AreRejected(ReservationStatus from, ReservationStatus to)
    {
        ReservationLifecycle.IsAllowed(from, to).Should().BeFalse();
    }

    [Fact]
    public void EveryStatus_IsReachableFromDraft()
    {
        // A state with no inbound path would be dead code in the enum. Breadth-first from Draft,
        // which is where every reservation starts (T01).
        var reached = new HashSet<ReservationStatus> { ReservationStatus.Draft };
        var queue = new Queue<ReservationStatus>([ReservationStatus.Draft]);

        while (queue.Count > 0)
        {
            foreach (var next in ReservationLifecycle.AllowedFrom(queue.Dequeue()))
            {
                if (reached.Add(next))
                {
                    queue.Enqueue(next);
                }
            }
        }

        reached.Should().BeEquivalentTo(AllStatuses);
    }
}

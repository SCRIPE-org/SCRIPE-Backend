using AstraFlow.Assertions;
using Venue.Domain.Entities;

namespace Venue.Application.Tests.Persistence;

/// <summary>
/// VEN-11A.1. Which reservation states count as capacity-holding.
///
/// <c>GetActiveAllocationsOverlappingAsync</c> supplies the <c>activeAllocations</c> input to
/// <c>ConflictEvaluator.Evaluate</c>, and that evaluation is the ONLY place the capacity limit is
/// enforced � <c>ResourceCapacityBucket</c> is an atomic counter with a non-negative floor and no
/// upper bound, because the bound lives on <c>SchedulableResource.CapacityPolicy</c> in a different
/// table. A state missing from this predicate is therefore a state that does not hold capacity, and
/// a second booking will be allowed over the top of it.
///
/// Decision Register D-01 names three capacity-holding states: <see cref="ReservationStatus.Held"/>,
/// <see cref="ReservationStatus.Confirmed"/> and <see cref="ReservationStatus.CheckedIn"/>. The
/// predicate shipped with only the first, which was safe purely because nothing could reach the
/// other two � T06 and T09 do not exist. Building T06 arms the defect, so the predicate is corrected
/// first, as its own slice, rather than inside the commit that makes it reachable.
///
/// These run against a real database (see <see cref="ReservationRepositoryTestHarness"/>). The rest
/// of this project substitutes <c>IReservationRepository</c>, which is exactly why a wrong
/// <c>WHERE</c> clause could never fail a test here.
/// </summary>
public sealed class ActiveAllocationPredicateTests
{
    private static readonly DateTime SlotStart = new(2026, 3, 1, 9, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime SlotEnd = new(2026, 3, 1, 10, 0, 0, DateTimeKind.Utc);

    private async Task<int> CountOverlappingAsync(
        ReservationRepositoryTestHarness harness,
        Guid tenantId,
        Guid resourceId
    )
    {
        await using var ctx = harness.CreateContext(tenantId);
        var allocations = await harness
            .CreateRepository(ctx)
            .GetActiveAllocationsOverlappingAsync(resourceId, SlotStart, SlotEnd);
        return allocations.Count;
    }

    // ------------------- the defect -------------------

    [Fact]
    public async Task ConfirmedReservation_HoldsCapacity()
    {
        // The VEN-11A.1 test. Before the fix this returns 0: a confirmed booking is invisible to the
        // conflict evaluator, which then judges an occupied slot free and allows a second booking
        // over it � double allocation, a P0 under CLAUDE.md �10.
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var resourceId = await harness.SeedResourceAsync(tenantId);

        await harness.SeedReservationAsync(
            tenantId,
            resourceId,
            SlotStart,
            SlotEnd,
            ReservationStatus.Confirmed
        );

        (await CountOverlappingAsync(harness, tenantId, resourceId))
            .Should()
            .Be(1, "a confirmed booking occupies the resource");
    }

    [Fact]
    public async Task CheckedInReservation_HoldsCapacity()
    {
        // D-01's third capacity-holding state, and the most physically obvious one: the customer is
        // on the resource. Same defect, reached by T09 rather than T06.
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var resourceId = await harness.SeedResourceAsync(tenantId);

        await harness.SeedReservationAsync(
            tenantId,
            resourceId,
            SlotStart,
            SlotEnd,
            ReservationStatus.CheckedIn
        );

        (await CountOverlappingAsync(harness, tenantId, resourceId))
            .Should()
            .Be(1, "a checked-in customer is physically using the resource");
    }

    [Fact]
    public async Task HeldConfirmedAndCheckedIn_AllCountTogether()
    {
        // The aggregate the evaluator actually consumes: three live bookings on one resource must
        // present as three competing allocations, not one.
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var resourceId = await harness.SeedResourceAsync(tenantId);

        await harness.SeedReservationAsync(
            tenantId,
            resourceId,
            SlotStart,
            SlotEnd,
            ReservationStatus.Held
        );
        await harness.SeedReservationAsync(
            tenantId,
            resourceId,
            SlotStart,
            SlotEnd,
            ReservationStatus.Confirmed
        );
        await harness.SeedReservationAsync(
            tenantId,
            resourceId,
            SlotStart,
            SlotEnd,
            ReservationStatus.CheckedIn
        );

        (await CountOverlappingAsync(harness, tenantId, resourceId)).Should().Be(3);
    }

    // ------------------- states that must NOT hold capacity -------------------

    [Theory]
    [InlineData(ReservationStatus.Draft)] // nothing binding yet
    [InlineData(ReservationStatus.Requested)] // asked for, not allocated
    [InlineData(ReservationStatus.PendingApproval)] // T05: awaiting a decision, allocation not granted
    [InlineData(ReservationStatus.Completed)] // the visit is over
    [InlineData(ReservationStatus.PartiallyFulfilled)]
    [InlineData(ReservationStatus.Cancelled)]
    [InlineData(ReservationStatus.Rejected)]
    [InlineData(ReservationStatus.Expired)]
    [InlineData(ReservationStatus.NoShow)] // the customer never arrived; the slot is resellable
    public async Task NonCapacityHoldingStates_DoNotBlock(ReservationStatus status)
    {
        // The other half of the predicate, and the half a careless fix breaks: widening it to "not
        // terminal" would make Draft and Requested consume capacity, so a customer could exhaust a
        // resource simply by opening booking forms. Asserted per state rather than as a count, so a
        // regression names the state it wrongly admitted.
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var resourceId = await harness.SeedResourceAsync(tenantId);

        await harness.SeedReservationAsync(tenantId, resourceId, SlotStart, SlotEnd, status);

        (await CountOverlappingAsync(harness, tenantId, resourceId))
            .Should()
            .Be(0, $"{status} does not hold capacity per D-01");
    }

    [Fact]
    public async Task PendingApproval_DoesNotBlock_EvenThoughItFollowsHeld()
    {
        // Called out separately because it is the tempting mistake: PendingApproval sits between
        // Held and Confirmed in the lifecycle, so a "everything from Held onward" reading would
        // include it. D-01 lists exactly three capacity-holding states and this is not one � an
        // override awaiting a decision has not been granted the resource.
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var resourceId = await harness.SeedResourceAsync(tenantId);

        await harness.SeedReservationAsync(
            tenantId,
            resourceId,
            SlotStart,
            SlotEnd,
            ReservationStatus.PendingApproval
        );

        (await CountOverlappingAsync(harness, tenantId, resourceId)).Should().Be(0);
    }

    // ------------------- scoping the fix must not widen -------------------

    [Fact]
    public async Task ConfirmedReservation_OnAnotherResource_DoesNotBlock()
    {
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var bookedResource = await harness.SeedResourceAsync(tenantId);
        var otherResource = await harness.SeedResourceAsync(tenantId);

        await harness.SeedReservationAsync(
            tenantId,
            bookedResource,
            SlotStart,
            SlotEnd,
            ReservationStatus.Confirmed
        );

        (await CountOverlappingAsync(harness, tenantId, otherResource)).Should().Be(0);
    }

    [Fact]
    public async Task ConfirmedReservation_OutsideTheInterval_DoesNotBlock()
    {
        // Half-open [start, end): a booking ending exactly when this one starts does not overlap.
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var resourceId = await harness.SeedResourceAsync(tenantId);

        await harness.SeedReservationAsync(
            tenantId,
            resourceId,
            SlotStart.AddHours(-1),
            SlotStart,
            ReservationStatus.Confirmed
        );

        (await CountOverlappingAsync(harness, tenantId, resourceId)).Should().Be(0);
    }

    [Fact]
    public async Task ConfirmedReservation_PartiallyOverlapping_Blocks()
    {
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var resourceId = await harness.SeedResourceAsync(tenantId);

        await harness.SeedReservationAsync(
            tenantId,
            resourceId,
            SlotStart.AddMinutes(30),
            SlotEnd.AddMinutes(30),
            ReservationStatus.Confirmed
        );

        (await CountOverlappingAsync(harness, tenantId, resourceId)).Should().Be(1);
    }

    [Fact]
    public async Task ConfirmedReservation_OfAnotherTenant_DoesNotBlock()
    {
        // The tenant fence is the ambient query filter's job, not the predicate's � asserted so
        // widening the status predicate cannot be mistaken for widening the tenant scope.
        await using var harness = new ReservationRepositoryTestHarness();
        var otherTenant = Guid.NewGuid();
        var resourceId = await harness.SeedResourceAsync(otherTenant);

        await harness.SeedReservationAsync(
            otherTenant,
            resourceId,
            SlotStart,
            SlotEnd,
            ReservationStatus.Confirmed
        );

        (await CountOverlappingAsync(harness, Guid.NewGuid(), resourceId)).Should().Be(0);
    }

    [Fact]
    public async Task Quantity_IsCarriedThrough_ForSharedCapacityEvaluation()
    {
        // The evaluator sums Quantity across active allocations, so a confirmed booking consuming
        // several units must report all of them.
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var resourceId = await harness.SeedResourceAsync(tenantId);

        await harness.SeedReservationAsync(
            tenantId,
            resourceId,
            SlotStart,
            SlotEnd,
            ReservationStatus.Confirmed,
            quantity: 4
        );

        await using var ctx = harness.CreateContext(tenantId);
        var allocations = await harness
            .CreateRepository(ctx)
            .GetActiveAllocationsOverlappingAsync(resourceId, SlotStart, SlotEnd);

        allocations.Should().ContainSingle().Which.Quantity.Should().Be(4);
    }

    [Fact]
    public async Task CheckIn_PreservesOccupancy_UntilCompletionRemovesIt()
    {
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var resourceId = await harness.SeedResourceAsync(tenantId);
        var reservationId = await harness.SeedReservationAsync(
            tenantId,
            resourceId,
            SlotStart,
            SlotEnd,
            ReservationStatus.Confirmed
        );

        await using (var context = harness.CreateContext(tenantId))
        {
            var repository = harness.CreateRepository(context);
            (
                await repository.TryTransitionStatusAsync(
                    reservationId,
                    ReservationStatus.Confirmed,
                    ReservationStatus.CheckedIn
                )
            )
                .Should()
                .Be(1);
        }

        (await CountOverlappingAsync(harness, tenantId, resourceId))
            .Should()
            .Be(1, "T09 changes operational state but retains the allocation");

        await using (var context = harness.CreateContext(tenantId))
        {
            var repository = harness.CreateRepository(context);
            (
                await repository.TryTransitionStatusAsync(
                    reservationId,
                    ReservationStatus.CheckedIn,
                    ReservationStatus.Completed
                )
            )
                .Should()
                .Be(1);
        }

        (await CountOverlappingAsync(harness, tenantId, resourceId))
            .Should()
            .Be(0, "T10 is terminal and no longer competes for capacity");
    }

    [Fact]
    public async Task NoShow_RemovesTheConfirmedAllocationFromAuthoritativeOccupancy()
    {
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var resourceId = await harness.SeedResourceAsync(tenantId);
        var reservationId = await harness.SeedReservationAsync(
            tenantId,
            resourceId,
            SlotStart,
            SlotEnd,
            ReservationStatus.Confirmed
        );

        await using (var context = harness.CreateContext(tenantId))
        {
            var repository = harness.CreateRepository(context);
            (
                await repository.TryTransitionStatusAsync(
                    reservationId,
                    ReservationStatus.Confirmed,
                    ReservationStatus.NoShow
                )
            )
                .Should()
                .Be(1);
        }

        (await CountOverlappingAsync(harness, tenantId, resourceId))
            .Should()
            .Be(0, "T12 releases the occurrence from booking-time occupancy truth");
    }
}

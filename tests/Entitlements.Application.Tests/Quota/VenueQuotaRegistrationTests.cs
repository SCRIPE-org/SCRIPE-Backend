using AwesomeAssertions;
using Core.Application.Abstractions;
using Entitlements.Infrastructure.Services;

namespace Entitlements.Application.Tests.Quota;

/// <summary>
/// VEN-01B. The Venue quota registration and the naming contract between the two modules that must
/// agree on it, plus the database-level consequences of provisioning and revocation.
///
/// The naming test is the load-bearing one. Entitlements decides what a counter row's ResourceType
/// is; ResourceSchedulingBooking decides what string it reserves against. Nothing connects them at
/// compile time unless they share a constant — and when they disagree, nothing fails: the reserve
/// simply finds no row and returns "no quota enforced", which is silently indistinguishable from a
/// tenant with no limit. That is precisely how booking quota came to be unenforced.
/// </summary>
public sealed class VenueQuotaRegistrationTests
{
    [Fact]
    public void VenueReservationQuota_IsRegisteredInTheFeatureMap()
    {
        QuotaCounterProvisioner
            .QuotaFeatureMap.Should()
            .ContainKey("Venue.MaxReservationsPerMonth")
            .WhoseValue.Should()
            .Be(QuotaResourceTypes.Reservation);
    }

    [Fact]
    public void CanonicalResourceType_IsTheShortLowercaseForm()
    {
        // Matches the convention the four Identity entries already follow ("admin", "role",
        // "subtenant", "usergroup") rather than repeating the feature name. Cheap to settle now
        // because no counter row for this type exists in any database yet; it stops being cheap the
        // moment VEN-01B ships.
        QuotaResourceTypes.Reservation.Should().Be("reservation");
    }

    [Fact]
    public void EveryMappedResourceType_IsAShortLowercaseIdentifier()
    {
        // Guards the convention itself, so a future entry cannot quietly reintroduce the
        // feature-name-as-resource-type shape that caused the original mismatch.
        foreach (var (feature, resourceType) in QuotaCounterProvisioner.QuotaFeatureMap)
        {
            resourceType.Should().NotContain(".", $"'{feature}' maps to '{resourceType}'");
            resourceType.Should().Be(resourceType.ToLowerInvariant());
        }
    }

    [Fact]
    public void ResourceTypes_FitTheColumn()
    {
        // QuotaCounter.ResourceType is MaxLength(50).
        foreach (var resourceType in QuotaCounterProvisioner.QuotaFeatureMap.Values)
        {
            resourceType.Length.Should().BeLessThanOrEqualTo(50);
        }
    }

    // ─────────────── provisioning and revocation, against the database ───────────────

    [Fact]
    public async Task DuplicateProvisioning_DoesNotEraseUsage()
    {
        // The end-to-end form of VEN-01A's D-Q4 guarantee: event redelivery is normal, and the
        // handler deliberately does not deduplicate, so this is what makes that safe.
        await using var harness = new QuotaCounterTestHarness();
        var tenantId = Guid.NewGuid();
        await harness.SeedCounterAsync(
            tenantId,
            QuotaResourceTypes.Reservation,
            used: 42,
            reserved: 3,
            max: 500
        );

        for (var i = 0; i < 3; i++)
        {
            await using var ctx = harness.CreateContext(tenantId);
            await harness
                .CreateRepository(ctx)
                .UpsertLimitsAsync(
                    tenantId,
                    QuotaResourceTypes.Reservation,
                    max: 500,
                    poolRootTenantId: null,
                    poolMax: -1
                );
        }

        var counter = await harness.ReadAsync(tenantId, QuotaResourceTypes.Reservation);
        counter!.Used.Should().Be(42);
        counter.Reserved.Should().Be(3);
    }

    [Fact]
    public async Task Revocation_ZeroesMax_AndPreservesUsageHistory()
    {
        // Approved policy: Max = 0, counter row retained. Usage history has to survive because
        // VEN-11's monthly reset and reconciliation both need it, and a deleted row would also
        // silently re-enable booking — TryReserveSlotAsync treats "no counter" as "no quota".
        await using var harness = new QuotaCounterTestHarness();
        var tenantId = Guid.NewGuid();
        await harness.SeedCounterAsync(
            tenantId,
            QuotaResourceTypes.Reservation,
            used: 17,
            reserved: 2,
            max: 500
        );

        await using (var ctx = harness.CreateContext(tenantId))
        {
            await harness.CreateRepository(ctx).SetMaxForTenantAsync(tenantId, 0);
        }

        var counter = await harness.ReadAsync(tenantId, QuotaResourceTypes.Reservation);
        counter.Should().NotBeNull("the counter must be retained, never deleted");
        counter!.Max.Should().Be(0);
        counter.Used.Should().Be(17, "confirmed reservations remain part of the record");
        counter.Reserved.Should().Be(2);
    }

    [Fact]
    public async Task Revocation_ZeroesEveryResourceTypeForTheTenant()
    {
        await using var harness = new QuotaCounterTestHarness();
        var tenantId = Guid.NewGuid();
        await harness.SeedCounterAsync(tenantId, QuotaResourceTypes.Reservation, used: 5, max: 500);
        await harness.SeedCounterAsync(tenantId, "admin", used: 2, max: 10);
        await harness.SeedCounterAsync(tenantId, "role", used: 1, max: 20);

        await using (var ctx = harness.CreateContext(tenantId))
        {
            await harness.CreateRepository(ctx).SetMaxForTenantAsync(tenantId, 0);
        }

        foreach (var type in new[] { QuotaResourceTypes.Reservation, "admin", "role" })
        {
            (await harness.ReadAsync(tenantId, type))!.Max.Should().Be(0, $"{type} must be zeroed");
        }
    }

    [Fact]
    public async Task Revocation_DoesNotTouchOtherTenants()
    {
        await using var harness = new QuotaCounterTestHarness();
        var revoked = Guid.NewGuid();
        var untouched = Guid.NewGuid();
        await harness.SeedCounterAsync(revoked, QuotaResourceTypes.Reservation, used: 5, max: 500);
        await harness.SeedCounterAsync(
            untouched,
            QuotaResourceTypes.Reservation,
            used: 9,
            max: 500
        );

        await using (var ctx = harness.CreateContext(revoked))
        {
            await harness.CreateRepository(ctx).SetMaxForTenantAsync(revoked, 0);
        }

        (await harness.ReadAsync(untouched, QuotaResourceTypes.Reservation))!
            .Max.Should()
            .Be(500, "revocation is scoped to one tenant");
    }

    [Fact]
    public async Task AfterRevocation_ReserveIsRefused()
    {
        // Max = 0 must actually close the fence, not merely record a number. Used + Reserved < 0 is
        // unsatisfiable, so the guarded UPDATE from VEN-01A affects no rows.
        await using var harness = new QuotaCounterTestHarness();
        var tenantId = Guid.NewGuid();
        await harness.SeedCounterAsync(
            tenantId,
            QuotaResourceTypes.Reservation,
            used: 17,
            reserved: 0,
            max: 500
        );

        await using (var ctx = harness.CreateContext(tenantId))
        {
            await harness.CreateRepository(ctx).SetMaxForTenantAsync(tenantId, 0);
        }

        await using (var ctx = harness.CreateContext(tenantId))
        {
            var granted = await harness
                .CreateRepository(ctx)
                .TryReserveSlotAsync(tenantId, QuotaResourceTypes.Reservation);

            granted.Should().BeFalse("a revoked subscription may not create new bookings");
        }
    }
}

using System.Data.Common;
using AwesomeAssertions;
using Core.Application.Abstractions;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Entitlements.Application.Tests.Quota;

/// <summary>
/// VEN-01A. The two integrity properties that are not about concurrency:
/// provisioning must not destroy usage (D-Q4), and the quota fence must fail closed (D-Q3).
/// </summary>
public sealed class QuotaProvisioningAndFailClosedTests
{
    private const string ResourceType = "admin";

    // ─────────────────────── provisioning does not erase usage ───────────────────────

    [Fact]
    public async Task UpsertLimits_PreservesUsedAndReserved_OnAnExistingCounter()
    {
        // F3, the defect this replaces: provisioning built a QuotaCounter with Used = 0 and
        // Reserved = 0 and the old entity-shaped Upsert copied all five columns off it, so every
        // provisioning run reset live usage to zero — and it ran on the subscription-downgrade path,
        // i.e. exactly when the limit was being REDUCED and an accurate count mattered most.
        await using var harness = new QuotaCounterTestHarness();
        var tenantId = Guid.NewGuid();
        await harness.SeedCounterAsync(tenantId, ResourceType, used: 7, reserved: 3, max: 20);

        await using (var ctx = harness.CreateContext(tenantId))
        {
            await harness
                .CreateRepository(ctx)
                .UpsertLimitsAsync(
                    tenantId,
                    ResourceType,
                    max: 5,
                    poolRootTenantId: null,
                    poolMax: -1
                );
        }

        var counter = await harness.ReadAsync(tenantId, ResourceType);
        counter!.Used.Should().Be(7, "provisioning changes entitlements, never usage");
        counter.Reserved.Should().Be(3);
        counter.Max.Should().Be(5, "the new limit must still be applied");
    }

    [Fact]
    public async Task UpsertLimits_UpdatesPoolConfiguration_WithoutTouchingUsage()
    {
        await using var harness = new QuotaCounterTestHarness();
        var tenantId = Guid.NewGuid();
        var poolRoot = Guid.NewGuid();
        await harness.SeedCounterAsync(tenantId, ResourceType, used: 4, reserved: 2, max: 10);

        await using (var ctx = harness.CreateContext(tenantId))
        {
            await harness
                .CreateRepository(ctx)
                .UpsertLimitsAsync(
                    tenantId,
                    ResourceType,
                    max: 10,
                    poolRootTenantId: poolRoot,
                    poolMax: 50
                );
        }

        var counter = await harness.ReadAsync(tenantId, ResourceType);
        counter!.PoolRootTenantId.Should().Be(poolRoot);
        counter.PoolMax.Should().Be(50);
        counter.Used.Should().Be(4);
        counter.Reserved.Should().Be(2);
    }

    [Fact]
    public async Task UpsertLimits_CreatesCounterWithZeroUsage_WhenNoneExists()
    {
        // Zero usage on INSERT is a different statement from zeroing usage on UPDATE: there is
        // genuinely no usage yet. Asserted so the distinction stays visible.
        await using var harness = new QuotaCounterTestHarness();
        var tenantId = Guid.NewGuid();

        await using (var ctx = harness.CreateContext(tenantId))
        {
            await harness
                .CreateRepository(ctx)
                .UpsertLimitsAsync(
                    tenantId,
                    ResourceType,
                    max: 8,
                    poolRootTenantId: null,
                    poolMax: -1
                );
        }

        var counter = await harness.ReadAsync(tenantId, ResourceType);
        counter.Should().NotBeNull();
        counter!.Max.Should().Be(8);
        counter.Used.Should().Be(0);
        counter.Reserved.Should().Be(0);
    }

    [Fact]
    public async Task RepeatedProvisioning_IsIdempotentForUsage()
    {
        // The downgrade path can fire more than once for a tenant. Usage must survive all of them.
        await using var harness = new QuotaCounterTestHarness();
        var tenantId = Guid.NewGuid();
        await harness.SeedCounterAsync(tenantId, ResourceType, used: 6, reserved: 1, max: 20);

        for (var i = 0; i < 3; i++)
        {
            await using var ctx = harness.CreateContext(tenantId);
            await harness
                .CreateRepository(ctx)
                .UpsertLimitsAsync(
                    tenantId,
                    ResourceType,
                    max: 9,
                    poolRootTenantId: null,
                    poolMax: -1
                );
        }

        var counter = await harness.ReadAsync(tenantId, ResourceType);
        counter!.Used.Should().Be(6);
        counter.Reserved.Should().Be(1);
        counter.Max.Should().Be(9);
    }

    // ─────────────────────────── fail closed ───────────────────────────

    private static QuotaCounterService ServiceOver(IQuotaCounterRepository repo)
    {
        // QuotaCounterService resolves its repository from a fresh DI scope per call, so the test
        // supplies a container rather than injecting the repository directly.
        var services = new ServiceCollection();
        services.AddScoped(_ => repo);

        return new QuotaCounterService(
            services.BuildServiceProvider(),
            NullLogger<QuotaCounterService>.Instance
        );
    }

    [Fact]
    public async Task Reserve_FailsClosed_WhenTheCounterSubsystemThrows()
    {
        // D-Q3. This returned TRUE before VEN-01A: any transient fault silently disabled quota
        // enforcement, and the only trace was a log line. A fence that opens under load is not a fence.
        var repo = Substitute.For<IQuotaCounterRepository>();
        repo.TryReserveSlotAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Throws(new InvalidOperationException("counter store unavailable"));

        var granted = await ServiceOver(repo).TryReserveSlotAsync(Guid.NewGuid(), ResourceType);

        granted.Should().BeFalse("a quota fence must refuse when it cannot verify the limit");
    }

    [Fact]
    public async Task Reserve_StillGrants_WhenTheRepositoryReportsNoQuotaRegime()
    {
        // The condition that must NOT be conflated with a failure: no counter row means no quota is
        // provisioned for this pair, which legitimately permits the create.
        var repo = Substitute.For<IQuotaCounterRepository>();
        repo.TryReserveSlotAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var granted = await ServiceOver(repo).TryReserveSlotAsync(Guid.NewGuid(), ResourceType);

        granted.Should().BeTrue();
    }

    [Fact]
    public async Task Reserve_Refuses_WhenTheRepositoryReportsQuotaFull()
    {
        var repo = Substitute.For<IQuotaCounterRepository>();
        repo.TryReserveSlotAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(false);

        var granted = await ServiceOver(repo).TryReserveSlotAsync(Guid.NewGuid(), ResourceType);

        granted.Should().BeFalse();
    }

    [Fact]
    public async Task NoOpService_StillGrants_SoAnUndeployedEntitlementsModuleIsNotAnOutage()
    {
        // The deployment-shaped counterpart to the catch above (D-Q3): "Entitlements is not
        // deployed" must keep granting, and it is served by a different type entirely. If this ever
        // flips to false, every deployment without the Entitlements module stops accepting creates.
        var noOp = new Core.Infrastructure.Features.NoOpQuotaCounterService();

        (await noOp.TryReserveSlotAsync(Guid.NewGuid(), ResourceType)).Should().BeTrue();
    }

    // ─────────────────────── database invariants (D-Q5) ───────────────────────

    [Fact]
    public async Task CheckConstraint_RejectsNegativeUsage_AtTheDatabase()
    {
        // Proves D-Q5 is ENFORCED, not merely declared in the model. The guarded UPDATEs already
        // make a negative unreachable through the repository, so this deliberately goes around them
        // with raw SQL — the constraint exists precisely for the case where some future code path
        // does not go through the repository, and a test that only exercised the repository would
        // never detect the constraint silently failing to be created.
        await using var harness = new QuotaCounterTestHarness();
        var tenantId = Guid.NewGuid();
        await harness.SeedCounterAsync(tenantId, ResourceType, used: 0, reserved: 0, max: 10);

        await using var ctx = harness.CreateContext(tenantId);

        var forceNegativeUsed = () =>
            ctx.Database.ExecuteSqlRawAsync("UPDATE quota_counters SET \"used\" = -1");
        var forceNegativeReserved = () =>
            ctx.Database.ExecuteSqlRawAsync("UPDATE quota_counters SET \"reserved\" = -1");

        await forceNegativeUsed
            .Should()
            .ThrowAsync<DbException>(
                "CK_QuotaCounters_Used_NonNegative must make negative usage unrepresentable"
            );
        await forceNegativeReserved
            .Should()
            .ThrowAsync<DbException>(
                "CK_QuotaCounters_Reserved_NonNegative must make negative reservations unrepresentable"
            );
    }

    [Fact]
    public async Task ReleaseAndDecrement_DoNotThrow_WhenTheSubsystemFails()
    {
        // Deliberately NOT fail-closed. These run on compensation paths — CreateHold's rollback and
        // the expiry job — where throwing would abort an unwind that has already committed its
        // business transaction, converting a leaked quota slot into corrupted booking state. The
        // slot leak is recoverable by reconciliation (F6, VEN-11B); the corruption would not be.
        var repo = Substitute.For<IQuotaCounterRepository>();
        repo.ReleaseReservationAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Throws(new InvalidOperationException("counter store unavailable"));
        repo.DecrementUsedAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Throws(new InvalidOperationException("counter store unavailable"));

        var service = ServiceOver(repo);
        var tenantId = Guid.NewGuid();

        await service
            .Invoking(s => s.ReleaseReservationAsync(tenantId, ResourceType))
            .Should()
            .NotThrowAsync();
        await service
            .Invoking(s => s.DecrementUsedAsync(tenantId, ResourceType))
            .Should()
            .NotThrowAsync();
    }
}

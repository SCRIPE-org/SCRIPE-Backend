using AstraFlow.Assertions;
using Core.Application.Idempotency;
using Core.Infrastructure.BackgroundJobs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Core.Application.Tests.Idempotency;

public sealed class IdempotencyReceiptPurgeJobTests
{
    private sealed class MockModulePurger(
        string moduleName,
        int purgeCount,
        bool shouldThrow = false
    ) : IIdempotencyReceiptPurger
    {
        public string ModuleName { get; } = moduleName;
        public DateTime? LastCutoffReceived { get; private set; }
        public bool Invoked { get; private set; }

        public Task<int> PurgeExpiredReceiptsAsync(
            DateTime cutoffUtc,
            CancellationToken ct = default
        )
        {
            Invoked = true;
            LastCutoffReceived = cutoffUtc;

            if (shouldThrow)
                throw new InvalidOperationException($"Simulated failure for module {ModuleName}");

            return Task.FromResult(purgeCount);
        }
    }

    [Fact]
    public async Task PurgeJob_Discovers_All_Module_Purgers_And_Applies_Configurable_Retention()
    {
        var services = new ServiceCollection();

        var crmPurger = new MockModulePurger("CRM", 5);
        var venuePurger = new MockModulePurger("Venue", 12);

        services.AddScoped<IIdempotencyReceiptPurger>(_ => crmPurger);
        services.AddScoped<IIdempotencyReceiptPurger>(_ => venuePurger);

        var provider = services.BuildServiceProvider();
        var scopeFactory = provider.GetRequiredService<IServiceScopeFactory>();

        var options = Microsoft.Extensions.Options.Options.Create(
            new IdempotencyOptions
            {
                DurableRetentionDays = 45, // Non-default 45 days
            }
        );

        var job = new IdempotencyReceiptPurgeJob(
            scopeFactory,
            NullLogger<IdempotencyReceiptPurgeJob>.Instance,
            options
        );

        var beforeRun = DateTime.UtcNow;
        await job.ExecuteAsync(CancellationToken.None);
        var afterRun = DateTime.UtcNow;

        // Verify both module purgers were discovered and invoked
        crmPurger.Invoked.Should().BeTrue();
        venuePurger.Invoked.Should().BeTrue();

        // Verify cutoff timestamp accurately reflects 45-day retention
        crmPurger.LastCutoffReceived.Should().NotBeNull();
        crmPurger.LastCutoffReceived!.Value.Should().BeGreaterThanOrEqualTo(beforeRun.AddDays(-45));
        crmPurger.LastCutoffReceived!.Value.Should().BeLessThanOrEqualTo(afterRun.AddDays(-45));

        venuePurger.LastCutoffReceived.Should().NotBeNull();
        venuePurger
            .LastCutoffReceived!.Value.Should()
            .BeGreaterThanOrEqualTo(beforeRun.AddDays(-45));
        venuePurger.LastCutoffReceived!.Value.Should().BeLessThanOrEqualTo(afterRun.AddDays(-45));
    }

    [Fact]
    public async Task PurgeJob_Is_Fault_Tolerant_Across_Modules()
    {
        var services = new ServiceCollection();

        var failingPurger = new MockModulePurger("FailingModule", 0, shouldThrow: true);
        var healthyPurger = new MockModulePurger("HealthyModule", 8, shouldThrow: false);

        services.AddScoped<IIdempotencyReceiptPurger>(_ => failingPurger);
        services.AddScoped<IIdempotencyReceiptPurger>(_ => healthyPurger);

        var provider = services.BuildServiceProvider();
        var scopeFactory = provider.GetRequiredService<IServiceScopeFactory>();

        var job = new IdempotencyReceiptPurgeJob(
            scopeFactory,
            NullLogger<IdempotencyReceiptPurgeJob>.Instance,
            Microsoft.Extensions.Options.Options.Create(new IdempotencyOptions())
        );

        // Should not throw even when one module purger fails
        var act = async () => await job.ExecuteAsync(CancellationToken.None);
        await act.Should().NotThrowAsync();

        failingPurger.Invoked.Should().BeTrue();
        healthyPurger.Invoked.Should().BeTrue();
    }
}

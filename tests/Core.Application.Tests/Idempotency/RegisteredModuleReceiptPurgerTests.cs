using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Idempotency;
using Core.Domain.Entities;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.Database;
using Core.Infrastructure.Idempotency;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using OrganizationCore.Infrastructure.Persistence;
using Xunit;

namespace Core.Application.Tests.Idempotency;

/// <summary>
/// Verifies that <see cref="RegisteredModuleReceiptPurger"/> discovers every registered module context via
/// <see cref="ModuleReceiptContextRegistry"/>, purges expired <see cref="ModuleIdempotencyReceipt"/> rows
/// cleanly across modules, skips contexts absent from partial hosts, and coexists with custom module purgers.
/// </summary>
public sealed class RegisteredModuleReceiptPurgerTests
{
    [Fact]
    public async Task PurgeJob_PurgesExpiredReceiptsAcrossRegisteredContexts_AndPreservesActiveRows()
    {
        var dbSuffix = Guid.NewGuid().ToString("N");
        var services = new ServiceCollection();

        services.AddLogging();
        services.AddSingleton(new DatabaseOptions());
        services.AddDbContext<PostgreSqlCoreDbContext>(opts =>
            opts.UseInMemoryDatabase($"core-purge-{dbSuffix}")
        );
        services.AddScoped<CoreDbContext>(sp =>
            sp.GetRequiredService<PostgreSqlCoreDbContext>()
        );
        services.AddDbContext<PostgreSqlOrganizationCoreDbContext>(opts =>
            opts.UseInMemoryDatabase($"org-purge-{dbSuffix}")
        );
        services.AddScoped<OrganizationCoreDbContext>(sp =>
            sp.GetRequiredService<PostgreSqlOrganizationCoreDbContext>()
        );

        var registry = new ModuleReceiptContextRegistry([
            new ModuleReceiptRegistration("Core", typeof(CoreDbContext)),
            new ModuleReceiptRegistration("OrganizationCore", typeof(OrganizationCoreDbContext)),
            new ModuleReceiptRegistration("UnloadedModule", typeof(MissingModuleDbContext)),
        ]);
        services.AddSingleton(registry);
        services.AddScoped<IIdempotencyReceiptPurger, RegisteredModuleReceiptPurger>();

        var customPurger = Substitute.For<IIdempotencyReceiptPurger>();
        customPurger.ModuleName.Returns("CRM");
        customPurger.PurgeExpiredReceiptsAsync(Arg.Any<DateTime>(), Arg.Any<CancellationToken>()).Returns(3);
        services.AddSingleton(customPurger);

        await using var provider = services.BuildServiceProvider();

        using (var seedScope = provider.CreateScope())
        {
            var coreDb = seedScope.ServiceProvider.GetRequiredService<CoreDbContext>();
            var orgDb = seedScope.ServiceProvider.GetRequiredService<OrganizationCoreDbContext>();

            var expiredTime = DateTime.UtcNow.AddDays(-45);
            var futureTime = DateTime.UtcNow.AddDays(5);

            coreDb.IdempotencyReceipts.AddRange(
                CreateReceipt("expired-core-1", expiredTime),
                CreateReceipt("active-core-1", futureTime)
            );
            orgDb.IdempotencyReceipts.AddRange(
                CreateReceipt("expired-org-1", expiredTime),
                CreateReceipt("expired-org-2", expiredTime),
                CreateReceipt("active-org-1", futureTime)
            );

            await coreDb.SaveChangesAsync();
            await orgDb.SaveChangesAsync();
        }

        var job = new IdempotencyReceiptPurgeJob(
            provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<IdempotencyReceiptPurgeJob>.Instance,
            Microsoft.Extensions.Options.Options.Create(new IdempotencyOptions { DurableRetentionDays = 30 })
        );

        await job.ExecuteAsync(CancellationToken.None);

        using var verifyScope = provider.CreateScope();
        var verifyCore = verifyScope.ServiceProvider.GetRequiredService<CoreDbContext>();
        var verifyOrg = verifyScope.ServiceProvider.GetRequiredService<OrganizationCoreDbContext>();

        var coreRemaining = await verifyCore
            .IdempotencyReceipts
            .IgnoreQueryFilters()
            .Select(r => r.KeyHash)
            .ToListAsync();
        var orgRemaining = await verifyOrg
            .IdempotencyReceipts
            .IgnoreQueryFilters()
            .Select(r => r.KeyHash)
            .ToListAsync();

        coreRemaining.Should().BeEquivalentTo(["active-core-1"]);
        orgRemaining.Should().BeEquivalentTo(["active-org-1"]);
        await customPurger
            .Received(1)
            .PurgeExpiredReceiptsAsync(Arg.Any<DateTime>(), Arg.Any<CancellationToken>());
    }

    private static ModuleIdempotencyReceipt CreateReceipt(
        string key,
        DateTime expiresAtUtc
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.Empty,
            ActorKey = "actor-test",
            Operation = "TestCommand",
            KeyHash = key,
            PayloadHash = "payload-hash",
            Status = IdempotencyReceiptStatus.Completed,
            CreatedAtUtc = expiresAtUtc.AddDays(-30),
            ExpiresAtUtc = expiresAtUtc,
        };

    private sealed class MissingModuleDbContext(
        DbContextOptions<MissingModuleDbContext> options,
        DatabaseOptions databaseOptions
    ) : BaseDbContext(options, databaseOptions);
}

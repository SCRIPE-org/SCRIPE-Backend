using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace CRM.Application.Tests.Seeding;

public sealed class CrmTenantBackfillPaginationTests
{
    private sealed class PagedStubTenantInfoResolver : ITenantInfoResolver
    {
        private readonly IReadOnlyList<TenantBasicInfo> _tenants;
        private readonly Guid? _failOnTenantId;

        public PagedStubTenantInfoResolver(
            IReadOnlyList<TenantBasicInfo> tenants,
            Guid? failOnTenantId = null
        )
        {
            _tenants = tenants;
            _failOnTenantId = failOnTenantId;
        }

        public List<int> RequestedPages { get; } = new();

        public Task<TenantBasicInfo?> GetByIdAsync(Guid tenantId, CancellationToken ct = default) =>
            Task.FromResult(_tenants.FirstOrDefault(t => t.Id == tenantId));

        public Task<Dictionary<Guid, TenantBasicInfo>> GetByIdsAsync(
            IEnumerable<Guid> tenantIds,
            CancellationToken ct = default
        )
        {
            var set = tenantIds.ToHashSet();
            return Task.FromResult(_tenants.Where(t => set.Contains(t.Id)).ToDictionary(t => t.Id));
        }

        public Task<IReadOnlyList<TenantBasicInfo>> SearchAsync(
            string? search,
            int maxResults = 50,
            CancellationToken ct = default
        ) => Task.FromResult<IReadOnlyList<TenantBasicInfo>>(_tenants.Take(maxResults).ToList());

        public Task<TenantBasicInfo?> GetByCodeAsync(string code, CancellationToken ct = default) =>
            Task.FromResult(
                _tenants.FirstOrDefault(t =>
                    t.Code.Equals(code, StringComparison.OrdinalIgnoreCase)
                )
            );

        public Task<(IReadOnlyList<TenantBasicInfo> Items, int TotalCount)> GetPagedAsync(
            int page,
            int pageSize,
            CancellationToken ct = default
        )
        {
            RequestedPages.Add(page);
            var slice = _tenants.Skip((page - 1) * pageSize).Take(pageSize).ToList();
            if (_failOnTenantId.HasValue && slice.Any(t => t.Id == _failOnTenantId.Value))
            {
                throw new InvalidOperationException("Simulated tenant resolver failure");
            }
            return Task.FromResult<(IReadOnlyList<TenantBasicInfo>, int)>((slice, _tenants.Count));
        }

        public Task<IReadOnlySet<Guid>> GetInternalTenantIdsAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlySet<Guid>>(
                _tenants.Where(t => t.IsInternal).Select(t => t.Id).ToHashSet()
            );
    }

    [Fact]
    public async Task CRMModuleSeeder_BackfillsBeyond1000Tenants_Idempotently()
    {
        const int totalTenants = 1250;
        var tenants = Enumerable
            .Range(1, totalTenants)
            .Select(i => new TenantBasicInfo(Guid.NewGuid(), $"Club {i}", $"CLUB{i:D4}"))
            .ToList();

        var resolver = new PagedStubTenantInfoResolver(tenants);
        var dbName = Guid.NewGuid().ToString("N");
        var options = new DbContextOptionsBuilder<SqlServerCRMDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;

        var services = new ServiceCollection();
        services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        services.AddSingleton<ITenantInfoResolver>(resolver);
        services.AddScoped<CRMDbContext>(_ => new SqlServerCRMDbContext(
            options,
            new DatabaseOptions()
        ));

        await using var sp = services.BuildServiceProvider();
        var seeder = new CRMModuleSeeder();

        // First run: backfills all 1,250 tenants across multiple pages (> 1,000 cap)
        await seeder.SeedAsync(sp);

        resolver.RequestedPages.Count.Should().BeGreaterThan(1);

        int firstRunPipelineCount;
        await using (var verifyCtx = new SqlServerCRMDbContext(options, new DatabaseOptions()))
        {
            firstRunPipelineCount = await verifyCtx.Pipelines.IgnoreQueryFilters().CountAsync();
            var settingsCount = await verifyCtx.TenantSettings.IgnoreQueryFilters().CountAsync();

            settingsCount.Should().Be(totalTenants);
            firstRunPipelineCount.Should().BeGreaterThanOrEqualTo(totalTenants);

            // Customize one tenant's settings to prove re-seeding preserves admin customizations
            var firstSettings = await verifyCtx.TenantSettings.IgnoreQueryFilters().FirstAsync();
            firstSettings.BaseCurrencyCode = "EUR";
            await verifyCtx.SaveChangesAsync();
        }

        // Second run: idempotent — zero duplicates and preserves customizations
        await seeder.SeedAsync(sp);

        await using (var verifyCtx = new SqlServerCRMDbContext(options, new DatabaseOptions()))
        {
            (await verifyCtx.Pipelines.IgnoreQueryFilters().CountAsync())
                .Should()
                .Be(firstRunPipelineCount);
            (await verifyCtx.TenantSettings.IgnoreQueryFilters().CountAsync())
                .Should()
                .Be(totalTenants);
            (
                await verifyCtx
                    .TenantSettings.IgnoreQueryFilters()
                    .CountAsync(s => s.BaseCurrencyCode == "EUR")
            )
                .Should()
                .Be(1);
        }
    }

    [Fact]
    public async Task CRMModuleSeeder_WhenBatchFails_PropagatesFailureWithoutSilentlySkipping()
    {
        var tenants = Enumerable
            .Range(1, 250)
            .Select(i => new TenantBasicInfo(Guid.NewGuid(), $"Club {i}", $"CLUB{i:D4}"))
            .ToList();

        var resolver = new PagedStubTenantInfoResolver(tenants, failOnTenantId: tenants[210].Id);
        var dbName = Guid.NewGuid().ToString("N");
        var options = new DbContextOptionsBuilder<SqlServerCRMDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;

        var services = new ServiceCollection();
        services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        services.AddSingleton<ITenantInfoResolver>(resolver);
        services.AddScoped<CRMDbContext>(_ => new SqlServerCRMDbContext(
            options,
            new DatabaseOptions()
        ));

        await using var sp = services.BuildServiceProvider();
        var seeder = new CRMModuleSeeder();

        var act = async () => await seeder.SeedAsync(sp);

        await act.Should()
            .ThrowAsync<InvalidOperationException>()
            .WithMessage("*Simulated tenant resolver failure*");
    }
}

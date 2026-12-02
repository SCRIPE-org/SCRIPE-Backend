using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Infrastructure.Database;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace CustomFields.Application.Tests.Seeding;

public sealed class CustomFieldsTenantBackfillPaginationTests
{
    private sealed class PagedStubTenantInfoResolver : ITenantInfoResolver
    {
        private readonly IReadOnlyList<TenantBasicInfo> _tenants;

        public PagedStubTenantInfoResolver(IReadOnlyList<TenantBasicInfo> tenants)
        {
            _tenants = tenants;
        }

        public List<int> RequestedPages { get; } = new();

        public Task<TenantBasicInfo?> GetByIdAsync(Guid tenantId, CancellationToken ct = default) =>
            Task.FromResult(_tenants.FirstOrDefault(t => t.Id == tenantId));

        public Task<Dictionary<Guid, TenantBasicInfo>> GetByIdsAsync(
            IEnumerable<Guid> tenantIds,
            CancellationToken ct = default
        ) => Task.FromResult(new Dictionary<Guid, TenantBasicInfo>());

        public Task<IReadOnlyList<TenantBasicInfo>> SearchAsync(
            string? search,
            int maxResults = 50,
            CancellationToken ct = default
        ) => Task.FromResult<IReadOnlyList<TenantBasicInfo>>(_tenants.Take(maxResults).ToList());

        public Task<TenantBasicInfo?> GetByCodeAsync(string code, CancellationToken ct = default) =>
            Task.FromResult<TenantBasicInfo?>(null);

        public Task<(IReadOnlyList<TenantBasicInfo> Items, int TotalCount)> GetPagedAsync(
            int page,
            int pageSize,
            CancellationToken ct = default
        )
        {
            RequestedPages.Add(page);
            var slice = _tenants.Skip((page - 1) * pageSize).Take(pageSize).ToList();
            return Task.FromResult<(IReadOnlyList<TenantBasicInfo>, int)>((slice, _tenants.Count));
        }

        public Task<IReadOnlySet<Guid>> GetInternalTenantIdsAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlySet<Guid>>(
                _tenants.Where(t => t.IsInternal).Select(t => t.Id).ToHashSet()
            );
    }

    [Fact]
    public async Task CustomFieldsModuleSeeder_BackfillsEncryptionKeysBeyond1000Tenants_Idempotently()
    {
        const int totalTenants = 1250;
        var tenants = Enumerable
            .Range(1, totalTenants)
            .Select(i => new TenantBasicInfo(Guid.NewGuid(), $"Tenant {i}", $"TEN{i:D4}"))
            .ToList();

        var resolver = new PagedStubTenantInfoResolver(tenants);
        var dbName = Guid.NewGuid().ToString("N");
        var options = new DbContextOptionsBuilder<SqlServerCustomFieldsDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;

        var provisionedIds = new HashSet<Guid>();
        var provisioner = Substitute.For<ITenantCryptographicProvisioner>();
        provisioner
            .ProvisionTenantKeyAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(async callInfo =>
            {
                var tenantId = callInfo.ArgAt<Guid>(0);
                var tenantCode = callInfo.ArgAt<string>(1);
                provisionedIds.Add(tenantId);
                await using var ctx = new SqlServerCustomFieldsDbContext(
                    options,
                    new DatabaseOptions()
                );
                ctx.CustomFieldTenantEncryptionKeys.Add(
                    new CustomFieldTenantEncryptionKey
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantId,
                        TenantCode = tenantCode,
                        ActiveVersion = 1,
                        EncryptedTenantSecret = "encrypted-dek",
                        Status = EncryptionKeyStatus.Active,
                        CreatedAt = DateTime.UtcNow,
                    }
                );
                await ctx.SaveChangesAsync();
                return Result.Success();
            });

        var services = new ServiceCollection();
        services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        services.AddSingleton<ITenantInfoResolver>(resolver);
        services.AddSingleton(provisioner);
        services.AddScoped<CustomFieldsDbContext>(_ => new SqlServerCustomFieldsDbContext(
            options,
            new DatabaseOptions()
        ));

        await using var sp = services.BuildServiceProvider();
        var seeder = new CustomFieldsModuleSeeder();

        // First run: provisions all 1,250 tenants across paginated batches
        await seeder.SeedAsync(sp);

        resolver.RequestedPages.Count.Should().BeGreaterThan(1);
        provisionedIds.Should().HaveCount(totalTenants);

        // Second run: already-provisioned keys are detected in batch and NOT re-provisioned
        provisionedIds.Clear();
        await seeder.SeedAsync(sp);
        provisionedIds.Should().BeEmpty();
    }

    [Fact]
    public async Task CustomFieldsModuleSeeder_WhenKeyProvisioningReturnsFailure_PropagatesWithoutSilentlySkipping()
    {
        var tenants = Enumerable
            .Range(1, 5)
            .Select(i => new TenantBasicInfo(Guid.NewGuid(), $"Tenant {i}", $"TEN{i:D4}"))
            .ToList();

        var resolver = new PagedStubTenantInfoResolver(tenants);
        var dbName = Guid.NewGuid().ToString("N");
        var options = new DbContextOptionsBuilder<SqlServerCustomFieldsDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;

        var provisioner = Substitute.For<ITenantCryptographicProvisioner>();
        provisioner
            .ProvisionTenantKeyAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Failure(new Error("Crypto.KmsUnavailable", "KMS unavailable")));

        var services = new ServiceCollection();
        services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        services.AddSingleton<ITenantInfoResolver>(resolver);
        services.AddSingleton(provisioner);
        services.AddScoped<CustomFieldsDbContext>(_ => new SqlServerCustomFieldsDbContext(
            options,
            new DatabaseOptions()
        ));

        await using var sp = services.BuildServiceProvider();
        var seeder = new CustomFieldsModuleSeeder();

        var act = async () => await seeder.SeedAsync(sp);

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*KMS unavailable*");
    }
}

using AstraFlow.Assertions;
using Core.Application.DataExchange;
using Core.Domain.Primitives;
using Core.Infrastructure.DataExchange;
using Microsoft.EntityFrameworkCore;

namespace DataTransfer.Application.Tests;

/// <summary>
/// Verifies that <see cref="EfCoreEntityDataExchangeProviderBase{TEntity,TDbContext}"/> enforces
/// fail-closed tenant scoping after <c>IgnoreQueryFilters()</c> for reflected <c>TenantId</c>
/// entities, rejects tenantless entities by default, and supports explicit tenantless opt-in.
/// </summary>
public sealed class EfCoreDataExchangeTenantScopeTests
{
    private sealed class ReflectedTenantEntity : AuditableEntity<Guid>
    {
        public Guid TenantId { get; set; }
        public string Name { get; set; } = string.Empty;
    }

    private sealed class TenantlessReferenceEntity : AuditableEntity<Guid>
    {
        public string Code { get; set; } = string.Empty;
    }

    private sealed class ExchangeScopeTestDbContext(
        DbContextOptions<ExchangeScopeTestDbContext> options
    ) : DbContext(options)
    {
        public DbSet<ReflectedTenantEntity> ReflectedItems => Set<ReflectedTenantEntity>();
        public DbSet<TenantlessReferenceEntity> ReferenceItems => Set<TenantlessReferenceEntity>();
    }

    private sealed class ReflectedTenantProvider(ExchangeScopeTestDbContext db)
        : EfCoreEntityDataExchangeProviderBase<ReflectedTenantEntity, ExchangeScopeTestDbContext>(
            db
        )
    {
        public override string EntityKey => "test.reflected-tenant";

        public ValueTask<ReflectedTenantEntity?> ExposeFindAsync(Guid id, Guid tenantId) =>
            FindExistingEntityAsync(
                new DataExchangeRowPayload(
                    "test.reflected-tenant",
                    1,
                    null,
                    new Dictionary<string, string?> { ["Id"] = id.ToString() },
                    new Dictionary<string, Guid>()
                ),
                BuildContext(tenantId)
            );

        protected override DataExchangeEntityDescriptor BuildDescriptor(Guid tenantId) =>
            CreateDescriptor(EntityKey);

        protected override string? ExtractExportColumnValue(
            ReflectedTenantEntity entity,
            string columnKey
        ) => columnKey == "Name" ? entity.Name : null;

        protected override ValueTask<ReflectedTenantEntity> CreateEntityAsync(
            DataExchangeRowPayload row,
            DataExchangeExecutionContext context
        ) =>
            ValueTask.FromResult(
                new ReflectedTenantEntity
                {
                    Id = Guid.NewGuid(),
                    TenantId = context.TenantId,
                    Name = row.Values.GetValueOrDefault("Name") ?? string.Empty,
                }
            );

        protected override ValueTask UpdateEntityAsync(
            ReflectedTenantEntity entity,
            DataExchangeRowPayload row,
            DataExchangeExecutionContext context
        ) => ValueTask.CompletedTask;
    }

    private sealed class UnoptedTenantlessProvider(ExchangeScopeTestDbContext db)
        : EfCoreEntityDataExchangeProviderBase<
            TenantlessReferenceEntity,
            ExchangeScopeTestDbContext
        >(db)
    {
        public override string EntityKey => "test.tenantless-denied";

        protected override DataExchangeEntityDescriptor BuildDescriptor(Guid tenantId) =>
            CreateDescriptor(EntityKey);

        protected override string? ExtractExportColumnValue(
            TenantlessReferenceEntity entity,
            string columnKey
        ) => entity.Code;

        protected override ValueTask<TenantlessReferenceEntity> CreateEntityAsync(
            DataExchangeRowPayload row,
            DataExchangeExecutionContext context
        ) => ValueTask.FromResult(new TenantlessReferenceEntity { Id = Guid.NewGuid() });

        protected override ValueTask UpdateEntityAsync(
            TenantlessReferenceEntity entity,
            DataExchangeRowPayload row,
            DataExchangeExecutionContext context
        ) => ValueTask.CompletedTask;
    }

    private sealed class OptedInTenantlessProvider(ExchangeScopeTestDbContext db)
        : EfCoreEntityDataExchangeProviderBase<
            TenantlessReferenceEntity,
            ExchangeScopeTestDbContext
        >(db)
    {
        public override string EntityKey => "test.tenantless-allowed";
        protected override bool AllowTenantlessEntity => true;

        protected override DataExchangeEntityDescriptor BuildDescriptor(Guid tenantId) =>
            CreateDescriptor(EntityKey);

        protected override string? ExtractExportColumnValue(
            TenantlessReferenceEntity entity,
            string columnKey
        ) => entity.Code;

        protected override ValueTask<TenantlessReferenceEntity> CreateEntityAsync(
            DataExchangeRowPayload row,
            DataExchangeExecutionContext context
        ) => ValueTask.FromResult(new TenantlessReferenceEntity { Id = Guid.NewGuid() });

        protected override ValueTask UpdateEntityAsync(
            TenantlessReferenceEntity entity,
            DataExchangeRowPayload row,
            DataExchangeExecutionContext context
        ) => ValueTask.CompletedTask;
    }

    [Fact]
    public async Task ReflectedTenantIdEntity_IsStrictlyIsolatedAcrossCountFindAndExport()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var itemA = new ReflectedTenantEntity
        {
            Id = Guid.NewGuid(),
            TenantId = tenantA,
            Name = "Alpha",
        };
        var itemB = new ReflectedTenantEntity
        {
            Id = Guid.NewGuid(),
            TenantId = tenantB,
            Name = "Beta",
        };

        await using var db = CreateDb();
        db.ReflectedItems.AddRange(itemA, itemB);
        await db.SaveChangesAsync();

        var provider = new ReflectedTenantProvider(db);

        (await provider.GetCurrentUsageCountAsync(tenantA)).Should().Be(1);
        (await provider.ExposeFindAsync(itemB.Id, tenantA)).Should().BeNull();
        (await provider.ExposeFindAsync(itemA.Id, tenantA)).Should().NotBeNull();

        var exported = new List<IReadOnlyDictionary<string, string?>>();
        await foreach (
            var row in provider.ExportRowsAsync(
                new DataExchangeExportQuery(
                    tenantA,
                    Search: null,
                    SelectedColumns: ["Name"],
                    Filters: null,
                    RestrictedFields: new HashSet<string>(StringComparer.OrdinalIgnoreCase),
                    MaxRows: 100
                )
            )
        )
        {
            exported.Add(row);
        }

        exported.Should().ContainSingle();
        exported[0]["Name"].Should().Be("Alpha");
    }

    [Fact]
    public async Task TenantlessEntityWithoutExplicitOptIn_FailsClosed()
    {
        await using var db = CreateDb();
        db.ReferenceItems.Add(new TenantlessReferenceEntity { Id = Guid.NewGuid(), Code = "REF1" });
        await db.SaveChangesAsync();

        var provider = new UnoptedTenantlessProvider(db);

        Func<Task> act = async () => await provider.GetCurrentUsageCountAsync(Guid.NewGuid());
        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task TenantlessEntityWithExplicitOptIn_Succeeds_AndEmptyTenantIdFailsClosed()
    {
        await using var db = CreateDb();
        db.ReferenceItems.Add(new TenantlessReferenceEntity { Id = Guid.NewGuid(), Code = "REF1" });
        await db.SaveChangesAsync();

        var provider = new OptedInTenantlessProvider(db);

        (await provider.GetCurrentUsageCountAsync(Guid.NewGuid())).Should().Be(1);

        Func<Task> emptyTenantAct = async () =>
            await provider.GetCurrentUsageCountAsync(Guid.Empty);
        await emptyTenantAct.Should().ThrowAsync<InvalidOperationException>();
    }

    private static ExchangeScopeTestDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<ExchangeScopeTestDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new ExchangeScopeTestDbContext(options);
    }

    private static DataExchangeExecutionContext BuildContext(Guid tenantId) =>
        new(
            tenantId,
            Guid.NewGuid(),
            Guid.NewGuid(),
            DataExchangeImportMode.Upsert,
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Id", "Name" },
            default,
            false,
            null,
            CancellationToken.None
        );

    private static DataExchangeEntityDescriptor CreateDescriptor(string key) =>
        new(
            key,
            "Test",
            "Test Entity",
            "اختبار",
            "Test description",
            "وصف",
            "DataTransfer.Enabled",
            "Test.Import",
            "test.import",
            "test.export",
            "test.create",
            "test.update",
            "test.view",
            null,
            false,
            false,
            [DataExchangeImportMode.Insert, DataExchangeImportMode.Upsert],
            [],
            [
                new("Id", "Id", "المعرف", DataExchangeColumnType.String),
                new("Name", "Name", "الاسم", DataExchangeColumnType.String, IsRequired: true),
            ]
        );
}

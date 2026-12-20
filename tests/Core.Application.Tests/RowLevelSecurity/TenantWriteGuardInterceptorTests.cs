using Core.Application.RowLevelSecurity;
using Core.Domain.Entities;
using Core.Domain.Exceptions;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Persistence;
using Core.Infrastructure.RowLevelSecurity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TestCommon.Authorization;
using Xunit;

namespace Core.Application.Tests.RowLevelSecurity;

/// <summary>
/// Real EF Core ChangeTracker (SQLite relational in-memory) tests for
/// <see cref="TenantWriteGuardInterceptor"/> verifying automatic tenant stamping,
/// cross-tenant insert/update/delete/re-parenting rejection, platform sentinel allowance,
/// audited elevation scopes, and Off/Audit/Enforce mode semantics.
/// </summary>
public sealed class TenantWriteGuardInterceptorTests
{
    private static readonly Guid TenantA = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid TenantB = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Fact]
    public async Task Added_StrictTenantEntity_WithEmptyTenantId_AutoStampsEffectiveTenantId()
    {
        await using var harness = await CreateHarnessAsync(
            FakeCurrentUser.Authenticated().ForTenant(TenantA),
            RlsEnforcementMode.Enforce
        );

        var entity = new StrictTenantRecord
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.Empty,
            Name = "auto-stamped",
        };
        harness.Context.StrictRecords.Add(entity);
        await harness.Context.SaveChangesAsync();

        Assert.Equal(TenantA, entity.TenantId);
        var persisted = await harness
            .Context.StrictRecords.AsNoTracking()
            .SingleAsync(r => r.Id == entity.Id);
        Assert.Equal(TenantA, persisted.TenantId);
    }

    [Fact]
    public async Task Added_StrictTenantEntity_WithForeignTenantId_ThrowsTenantIsolationViolationException()
    {
        await using var harness = await CreateHarnessAsync(
            FakeCurrentUser.Authenticated().ForTenant(TenantA),
            RlsEnforcementMode.Enforce
        );

        harness.Context.StrictRecords.Add(
            new StrictTenantRecord
            {
                Id = Guid.NewGuid(),
                TenantId = TenantB,
                Name = "forged-insert",
            }
        );

        var ex = await Assert.ThrowsAsync<TenantIsolationViolationException>(() =>
            harness.Context.SaveChangesAsync()
        );

        Assert.Equal(nameof(StrictTenantRecord), ex.EntityName);
        Assert.Equal("Insert", ex.Operation);
        Assert.Equal(TenantA, ex.ActorTenantId);
        Assert.Equal(TenantB, ex.EntityTenantId);
    }

    [Fact]
    public async Task Modified_ForeignOriginalTenantId_ThrowsTenantIsolationViolationException()
    {
        var recordId = Guid.NewGuid();
        await using var connection = OpenSqliteInMemory();
        await SeedRecordAsync(connection, recordId, TenantB, "tenant-b-original");

        await using var tenantAContext = CreateContext(
            connection,
            FakeCurrentUser.Authenticated().ForTenant(TenantA),
            RlsEnforcementMode.Enforce
        );

        var loaded = await tenantAContext.StrictRecords.SingleAsync(r => r.Id == recordId);
        loaded.Name = "tampered-by-a";

        var ex = await Assert.ThrowsAsync<TenantIsolationViolationException>(() =>
            tenantAContext.SaveChangesAsync()
        );

        Assert.Equal("Update", ex.Operation);
        Assert.Equal(TenantA, ex.ActorTenantId);
        Assert.Equal(TenantB, ex.OriginalEntityTenantId);
    }

    [Fact]
    public async Task Modified_TenantIdReParenting_ThrowsTenantIsolationViolationException()
    {
        var recordId = Guid.NewGuid();
        await using var connection = OpenSqliteInMemory();
        await SeedRecordAsync(connection, recordId, TenantA, "tenant-a-original");

        await using var tenantAContext = CreateContext(
            connection,
            FakeCurrentUser.Authenticated().ForTenant(TenantA),
            RlsEnforcementMode.Enforce
        );

        var loaded = await tenantAContext.StrictRecords.SingleAsync(r => r.Id == recordId);
        loaded.TenantId = TenantB; // Cross-tenant re-parenting attack

        var ex = await Assert.ThrowsAsync<TenantIsolationViolationException>(() =>
            tenantAContext.SaveChangesAsync()
        );

        Assert.Equal("ReParent", ex.Operation);
        Assert.Equal(TenantA, ex.OriginalEntityTenantId);
        Assert.Equal(TenantB, ex.EntityTenantId);
    }

    [Fact]
    public async Task Deleted_ForeignTenantEntity_ThrowsTenantIsolationViolationException()
    {
        var recordId = Guid.NewGuid();
        await using var connection = OpenSqliteInMemory();
        await SeedRecordAsync(connection, recordId, TenantB, "tenant-b-victim");

        await using var tenantAContext = CreateContext(
            connection,
            FakeCurrentUser.Authenticated().ForTenant(TenantA),
            RlsEnforcementMode.Enforce
        );

        var loaded = await tenantAContext.StrictRecords.SingleAsync(r => r.Id == recordId);
        tenantAContext.StrictRecords.Remove(loaded);

        var ex = await Assert.ThrowsAsync<TenantIsolationViolationException>(() =>
            tenantAContext.SaveChangesAsync()
        );

        Assert.Equal("Delete", ex.Operation);
        Assert.Equal(TenantA, ex.ActorTenantId);
        Assert.Equal(TenantB, ex.OriginalEntityTenantId);
    }

    [Fact]
    public async Task PlatformSentinelInfrastructureEntities_RequirePlatformScopeOrBypass_AndBlockTenantEmptyGuidForgery()
    {
        // 1. Platform-scoped admin CAN insert and update Guid.Empty platform sentinel rows
        await using var platformHarness = await CreateHarnessAsync(
            FakeCurrentUser.SystemProtectedAdmin(),
            RlsEnforcementMode.Enforce
        );

        var receipt = new ModuleIdempotencyReceipt
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.Empty,
            ActorKey = "platform",
            Operation = "TestOp",
            KeyHash = "key-1",
            PayloadHash = "abc",
            Status = IdempotencyReceiptStatus.Completed,
            CreatedAtUtc = DateTime.UtcNow,
            ExpiresAtUtc = DateTime.UtcNow.AddHours(1),
        };
        var counter = new CoreSequenceCounter
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.Empty,
            SequenceKey = "INV",
            PeriodKey = "2026",
            LastNumber = 1,
            UpdatedAtUtc = DateTime.UtcNow,
        };

        platformHarness.Context.IdempotencyReceipts.Add(receipt);
        platformHarness.Context.SequenceCounters.Add(counter);
        await platformHarness.Context.SaveChangesAsync();

        counter.LastNumber = 2;
        await platformHarness.Context.SaveChangesAsync();

        Assert.Equal(
            2,
            (await platformHarness.Context.SequenceCounters.AsNoTracking().SingleAsync()).LastNumber
        );

        // 2. Unauthenticated caller without elevation MUST NOT write Guid.Empty sentinel rows
        await using var anonHarness = await CreateHarnessAsync(
            FakeCurrentUser.Anonymous(),
            RlsEnforcementMode.Enforce
        );
        anonHarness.Context.IdempotencyReceipts.Add(
            new ModuleIdempotencyReceipt
            {
                Id = Guid.NewGuid(),
                TenantId = Guid.Empty,
                ActorKey = "anon",
                Operation = "ForgedOp",
                KeyHash = "k-anon",
                PayloadHash = "p",
                Status = IdempotencyReceiptStatus.Completed,
                CreatedAtUtc = DateTime.UtcNow,
                ExpiresAtUtc = DateTime.UtcNow.AddHours(1),
            }
        );
        await Assert.ThrowsAsync<TenantIsolationViolationException>(() =>
            anonHarness.Context.SaveChangesAsync()
        );

        // 3. Regular tenant caller CAN write own TenantA receipt, but MUST NOT forge Guid.Empty sentinel rows
        await using var tenantHarness = await CreateHarnessAsync(
            FakeCurrentUser.Authenticated().ForTenant(TenantA),
            RlsEnforcementMode.Enforce
        );
        tenantHarness.Context.IdempotencyReceipts.Add(
            new ModuleIdempotencyReceipt
            {
                Id = Guid.NewGuid(),
                TenantId = TenantA,
                ActorKey = "tenant-a",
                Operation = "ValidTenantOp",
                KeyHash = "k-a",
                PayloadHash = "p",
                Status = IdempotencyReceiptStatus.Completed,
                CreatedAtUtc = DateTime.UtcNow,
                ExpiresAtUtc = DateTime.UtcNow.AddHours(1),
            }
        );
        await tenantHarness.Context.SaveChangesAsync();

        tenantHarness.Context.IdempotencyReceipts.Add(
            new ModuleIdempotencyReceipt
            {
                Id = Guid.NewGuid(),
                TenantId = Guid.Empty,
                ActorKey = "tenant-a",
                Operation = "ForgedPlatformOp",
                KeyHash = "k-empty",
                PayloadHash = "p",
                Status = IdempotencyReceiptStatus.Completed,
                CreatedAtUtc = DateTime.UtcNow,
                ExpiresAtUtc = DateTime.UtcNow.AddHours(1),
            }
        );
        await Assert.ThrowsAsync<TenantIsolationViolationException>(() =>
            tenantHarness.Context.SaveChangesAsync()
        );
    }

    [Fact]
    public async Task AlternateTenantDiscriminators_ScopedTenantIdAndMemberTenantId_EnforceIsolationAndBlockReParenting()
    {
        await using var harness = await CreateHarnessAsync(
            FakeCurrentUser.Authenticated().ForTenant(TenantA),
            RlsEnforcementMode.Enforce
        );

        // Same-tenant inserts succeed
        var scoped = new ScopedTenantRecord
        {
            Id = Guid.NewGuid(),
            ScopedTenantId = TenantA,
            Name = "scoped-a",
        };
        var member = new MemberTenantRecord
        {
            Id = Guid.NewGuid(),
            MemberTenantId = TenantA,
            Name = "member-a",
        };
        harness.Context.ScopedRecords.Add(scoped);
        harness.Context.MemberRecords.Add(member);
        await harness.Context.SaveChangesAsync();

        // Cross-tenant re-parenting on MemberTenantId is blocked
        member.MemberTenantId = TenantB;
        var reParentEx = await Assert.ThrowsAsync<TenantIsolationViolationException>(() =>
            harness.Context.SaveChangesAsync()
        );
        Assert.Equal("ReParent", reParentEx.Operation);
        member.MemberTenantId = TenantA;

        // Cross-tenant insert on ScopedTenantId is blocked
        harness.Context.ScopedRecords.Add(
            new ScopedTenantRecord
            {
                Id = Guid.NewGuid(),
                ScopedTenantId = TenantB,
                Name = "forged-scoped-b",
            }
        );
        var insertEx = await Assert.ThrowsAsync<TenantIsolationViolationException>(() =>
            harness.Context.SaveChangesAsync()
        );
        Assert.Equal("Insert", insertEx.Operation);
        Assert.Equal(nameof(ScopedTenantRecord), insertEx.EntityName);
    }

    [Fact]
    public async Task ElevationScopes_AllowSystemSeederAndPlatformCrossTenant_ButNotHierarchyRead()
    {
        await using var connection = OpenSqliteInMemory();
        await using var context = CreateContext(
            connection,
            FakeCurrentUser.Authenticated().ForTenant(TenantA),
            RlsEnforcementMode.Enforce
        );
        await context.Database.EnsureCreatedAsync();

        // 1. SystemSeeder via SeedingScope allows foreign-tenant insert
        using (SeedingScope.Begin())
        {
            context.StrictRecords.Add(
                new StrictTenantRecord
                {
                    Id = Guid.NewGuid(),
                    TenantId = TenantB,
                    Name = "seeded-b",
                }
            );
            await context.SaveChangesAsync();
        }

        // 2. PlatformCrossTenant elevation allows cross-tenant re-parenting
        var elevation = new RlsElevationScope(NullLogger<RlsElevationScope>.Instance);
        var record = await context.StrictRecords.FirstAsync(r => r.Name == "seeded-b");
        using (
            elevation.Begin(
                RlsElevationReason.PlatformCrossTenant,
                "Verified cross-tenant admin transfer"
            )
        )
        {
            record.TenantId = TenantA;
            await context.SaveChangesAsync();
        }

        Assert.Equal(
            TenantA,
            (
                await context.StrictRecords.AsNoTracking().SingleAsync(r => r.Id == record.Id)
            ).TenantId
        );

        // 3. HierarchyRead is strictly read-only and MUST NOT bypass TenantWriteGuardInterceptor
        using (
            elevation.Begin(
                RlsElevationReason.HierarchyRead,
                "Hierarchy read must remain read-only"
            )
        )
        {
            context.StrictRecords.Add(
                new StrictTenantRecord
                {
                    Id = Guid.NewGuid(),
                    TenantId = TenantB,
                    Name = "blocked-under-hierarchy",
                }
            );
            await Assert.ThrowsAsync<TenantIsolationViolationException>(() =>
                context.SaveChangesAsync()
            );
        }
    }

    [Theory]
    [InlineData(RlsEnforcementMode.Off, true)]
    [InlineData(RlsEnforcementMode.Audit, true)]
    [InlineData(RlsEnforcementMode.Enforce, false)]
    public async Task EnforcementModes_OffAndAuditPermitCrossTenantWrite_EnforceBlocksIt(
        RlsEnforcementMode mode,
        bool shouldSucceed
    )
    {
        await using var harness = await CreateHarnessAsync(
            FakeCurrentUser.Authenticated().ForTenant(TenantA),
            mode
        );

        harness.Context.StrictRecords.Add(
            new StrictTenantRecord
            {
                Id = Guid.NewGuid(),
                TenantId = TenantB,
                Name = $"mode-{mode}",
            }
        );

        if (shouldSucceed)
        {
            var written = await harness.Context.SaveChangesAsync();
            Assert.Equal(1, written);
        }
        else
        {
            await Assert.ThrowsAsync<TenantIsolationViolationException>(() =>
                harness.Context.SaveChangesAsync()
            );
        }
    }

    private static SqliteConnection OpenSqliteInMemory()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        return conn;
    }

    private static async Task SeedRecordAsync(
        SqliteConnection connection,
        Guid id,
        Guid tenantId,
        string name
    )
    {
        await using var seedContext = CreateContext(
            connection,
            FakeCurrentUser.SystemProtectedAdmin(),
            RlsEnforcementMode.Off
        );
        await seedContext.Database.EnsureCreatedAsync();
        seedContext.StrictRecords.Add(
            new StrictTenantRecord
            {
                Id = id,
                TenantId = tenantId,
                Name = name,
            }
        );
        await seedContext.SaveChangesAsync();
    }

    private static async Task<SqliteHarness> CreateHarnessAsync(
        FakeCurrentUser user,
        RlsEnforcementMode mode
    )
    {
        var conn = OpenSqliteInMemory();
        var ctx = CreateContext(conn, user, mode);
        await ctx.Database.EnsureCreatedAsync();
        return new SqliteHarness(conn, ctx);
    }

    private static WriteGuardTestDbContext CreateContext(
        SqliteConnection connection,
        FakeCurrentUser user,
        RlsEnforcementMode mode
    )
    {
        var accessor = new RlsSessionContextAccessor(user, new RlsElevationScope());
        var interceptor = new TenantWriteGuardInterceptor(
            accessor,
            Microsoft.Extensions.Options.Options.Create(
                new RowLevelSecurityOptions { Enabled = true, EnforcementMode = mode }
            ),
            NullLogger<TenantWriteGuardInterceptor>.Instance
        );

        var options = new DbContextOptionsBuilder<WriteGuardTestDbContext>()
            .UseSqlite(connection)
            .AddInterceptors(interceptor)
            .Options;

        return new WriteGuardTestDbContext(options);
    }

    private sealed class SqliteHarness(SqliteConnection connection, WriteGuardTestDbContext context)
        : IAsyncDisposable
    {
        public WriteGuardTestDbContext Context { get; } = context;

        public async ValueTask DisposeAsync()
        {
            await Context.DisposeAsync();
            await connection.DisposeAsync();
        }
    }

    private sealed class StrictTenantRecord
    {
        public Guid Id { get; set; }
        public Guid TenantId { get; set; }
        public string Name { get; set; } = string.Empty;
    }

    private sealed class HybridOptionalTenantRecord
    {
        public Guid Id { get; set; }
        public Guid? TenantId { get; set; }
        public string Name { get; set; } = string.Empty;
    }

    private sealed class ScopedTenantRecord
    {
        public Guid Id { get; set; }
        public Guid? ScopedTenantId { get; set; }
        public string Name { get; set; } = string.Empty;
    }

    private sealed class MemberTenantRecord
    {
        public Guid Id { get; set; }
        public Guid MemberTenantId { get; set; }
        public string Name { get; set; } = string.Empty;
    }

    private sealed class WriteGuardTestDbContext(DbContextOptions<WriteGuardTestDbContext> options)
        : DbContext(options)
    {
        public DbSet<StrictTenantRecord> StrictRecords => Set<StrictTenantRecord>();
        public DbSet<HybridOptionalTenantRecord> HybridRecords => Set<HybridOptionalTenantRecord>();
        public DbSet<ScopedTenantRecord> ScopedRecords => Set<ScopedTenantRecord>();
        public DbSet<MemberTenantRecord> MemberRecords => Set<MemberTenantRecord>();
        public DbSet<ModuleIdempotencyReceipt> IdempotencyReceipts =>
            Set<ModuleIdempotencyReceipt>();
        public DbSet<CoreSequenceCounter> SequenceCounters => Set<CoreSequenceCounter>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<StrictTenantRecord>().HasKey(x => x.Id);
            modelBuilder.Entity<HybridOptionalTenantRecord>().HasKey(x => x.Id);
            modelBuilder.Entity<ScopedTenantRecord>().HasKey(x => x.Id);
            modelBuilder.Entity<MemberTenantRecord>().HasKey(x => x.Id);
            modelBuilder.Entity<ModuleIdempotencyReceipt>().HasKey(x => x.Id);
            modelBuilder.Entity<CoreSequenceCounter>().HasKey(x => x.Id);
        }
    }
}

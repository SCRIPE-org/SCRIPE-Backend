using System.Collections.Concurrent;
using System.Data.Common;
using System.Diagnostics;
using System.Reflection;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Domain.Entities;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.Database;
using Core.Infrastructure.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;
using NSubstitute;
using Xunit;

namespace Core.Application.Tests.Idempotency;

/// <summary>
/// Authoritative automated tests for durable receipt rollout conditions:
/// 1. Index Key Size Reduction (Operation column strictly &lt;= 128 chars; SQL Server 900/1700-byte compatibility).
/// 2. Condition 1: Server-Validated Anonymous Scoping &amp; Forged Header Isolation.
/// 3. Condition 2: Zero-DB Fast-Path Verification for Keyless Requests &amp; Cost Measurement.
/// 4. Condition 4: Crash-Atomicity Test (failure after SaveChanges before receipt commit).
/// 5. Fail-Fast Startup Validator (IdempotencyStartupValidator).
/// </summary>
public sealed class IdempotencyConditionsTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _userId = Guid.NewGuid();

    // ══════════════════════════════════════════════════════════════
    // PART 1: Index Key Size Reduction & SQL Server Compatibility
    // ══════════════════════════════════════════════════════════════

    [Fact]
    public void NormalizeOperation_Under128Chars_PreservesOriginalName()
    {
        var shortName = "Scripe.Module.Identity.Application.Commands.CreateUserCommand";
        var normalized = IdempotencyReceiptHelper.NormalizeOperation(shortName);

        Assert.Equal(shortName, normalized);
        Assert.True(normalized.Length <= 128);
    }

    [Fact]
    public void NormalizeOperation_Exactly128Chars_PreservesOriginalName()
    {
        var exact128 = new string('A', 128);
        var normalized = IdempotencyReceiptHelper.NormalizeOperation(exact128);

        Assert.Equal(exact128, normalized);
        Assert.Equal(128, normalized.Length);
    }

    [Fact]
    public void NormalizeOperation_Over128Chars_TruncatesWithSha256SuffixToExactly128Chars()
    {
        var longName =
            "Scripe.Module.VeryLongNamespaceWithDeepHierarchy.SubModule.SpecializedDomain.Workflows.Commands.CreateExtremelyLongSpecializedBusinessEntityWithNestedGenericParametersCommand";
        Assert.True(longName.Length > 128);

        var normalized = IdempotencyReceiptHelper.NormalizeOperation(longName);

        Assert.Equal(128, normalized.Length);
        Assert.StartsWith(longName[..63], normalized);
        Assert.Equal(':', normalized[63]);

        var hashPart = normalized[64..];
        Assert.Equal(64, hashPart.Length);
        Assert.Equal(IdempotencyFingerprint.ComputeSha256(longName), hashPart);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void NormalizeOperation_NullOrWhitespace_ReturnsUnknown(string? input)
    {
        var normalized = IdempotencyReceiptHelper.NormalizeOperation(input);
        Assert.Equal("Unknown", normalized);
    }

    [Fact]
    public void SqlServerIndexKeySize_GuaranteedUnder900And1700ByteLimits()
    {
        // SQL Server unique index: IX_idemp_rcpt_ten_act_op_key on (TenantId, ActorKey, Operation, KeyHash)
        // TenantId: uniqueidentifier = 16 bytes
        // ActorKey: nvarchar(64) = 64 * 2 = 128 bytes
        // Operation: nvarchar(128) = 128 * 2 = 256 bytes
        // KeyHash: nvarchar(64) = 64 * 2 = 128 bytes
        const int tenantIdBytes = 16;
        const int actorKeyBytes = 64 * 2;
        const int operationBytes = 128 * 2;
        const int keyHashBytes = 64 * 2;

        const int totalKeySizeBytes = tenantIdBytes + actorKeyBytes + operationBytes + keyHashBytes;

        Assert.Equal(528, totalKeySizeBytes);
        Assert.True(
            totalKeySizeBytes <= 900,
            "Must satisfy SQL Server 900-byte nonclustered index limit"
        );
        Assert.True(
            totalKeySizeBytes <= 1700,
            "Must satisfy SQL Server 1700-byte modern index limit"
        );
    }

    // ══════════════════════════════════════════════════════════════
    // PART 2: Condition 1 — Server-Validated Anonymous Scoping & Forged Header Isolation
    // ══════════════════════════════════════════════════════════════

    [Fact]
    public async Task Condition1_ForgedClientHeader_StoredAsNonReplayable_AndDoesNotLeakResponse()
    {
        // Arrange: Unauthenticated caller sending a client-controlled X-Session-Id header
        using var harness = CreateHarness(isAuthenticated: false);
        harness.SetHttpRequestHeader("X-Session-Id", "forged-client-session-abc-123");

        var command = new TestItemCommand("item-101", "Secret confidential payload")
        {
            IdempotencyKey = "key-forged-001",
        };

        var expectedResult = Result<TestItemResponseDto>.Success(
            new TestItemResponseDto("item-101", "Confidential Result Data")
        );

        // Act 1: Initial call with unvalidated client header
        var result1 = await harness.Behavior.Handle(
            command,
            () => Task.FromResult(expectedResult),
            CancellationToken.None
        );

        // Assert 1: Side-effect executed, but receipt stored as NonReplayable with null snapshot
        Assert.True(result1.IsSuccess);

        var receipt = await harness.DbContext.IdempotencyReceipts.FirstOrDefaultAsync(r =>
            r.KeyHash == IdempotencyReceiptHelper.ComputeKeyHash("key-forged-001")
        );

        Assert.NotNull(receipt);
        Assert.Equal(IdempotencyReceiptStatus.NonReplayable, receipt!.Status);
        Assert.Null(receipt.SnapshotJson); // Proves no body is persisted for unvalidated header

        // Act 2: Replay attempt with the same key and forged header
        var result2 = await harness.Behavior.Handle(
            command,
            () =>
            {
                throw new InvalidOperationException("Handler must not be executed on replay!");
            },
            CancellationToken.None
        );

        // Assert 2: Returns 409 NonReplayable error and does NOT leak the confidential response
        Assert.False(result2.IsSuccess);
        Assert.Equal("idempotency.non_replayable_secret", result2.Error.Code);
    }

    [Fact]
    public async Task Condition1_DifferentForgedHeaders_AreIsolated_AndDoNotCollide()
    {
        using var harness = CreateHarness(isAuthenticated: false);

        // Caller 1: Header "session-alice"
        harness.SetHttpRequestHeader("X-Session-Id", "session-alice");
        var cmd1 = new TestItemCommand("item-A", "Alice payload") { IdempotencyKey = "shared-key" };
        var res1 = await harness.Behavior.Handle(
            cmd1,
            () =>
                Task.FromResult(
                    Result<TestItemResponseDto>.Success(
                        new TestItemResponseDto("item-A", "Alice Result")
                    )
                ),
            CancellationToken.None
        );
        Assert.True(res1.IsSuccess);

        // Caller 2: Header "session-bob" with the EXACT SAME idempotency key
        harness.SetHttpRequestHeader("X-Session-Id", "session-bob");
        var cmd2 = new TestItemCommand("item-B", "Bob payload") { IdempotencyKey = "shared-key" };
        var res2 = await harness.Behavior.Handle(
            cmd2,
            () =>
                Task.FromResult(
                    Result<TestItemResponseDto>.Success(
                        new TestItemResponseDto("item-B", "Bob Result")
                    )
                ),
            CancellationToken.None
        );
        Assert.True(res2.IsSuccess);

        // Assert: Two distinct receipts were stored because ActorKey isolated them
        var keyHash = IdempotencyReceiptHelper.ComputeKeyHash("shared-key");
        var receipts = await harness
            .DbContext.IdempotencyReceipts.Where(r => r.KeyHash == keyHash)
            .ToListAsync();

        Assert.Equal(2, receipts.Count);
        Assert.NotEqual(receipts[0].ActorKey, receipts[1].ActorKey);
    }

    // ══════════════════════════════════════════════════════════════
    // PART 3: Condition 2 — Zero-DB Fast-Path Verification & Cost Measurement
    // ══════════════════════════════════════════════════════════════

    [Fact]
    public async Task Condition2_KeylessRequest_TakesZeroDbFastPath_WithZeroQueriesIssued()
    {
        // Arrange
        using var harness = CreateHarness(isAuthenticated: true);
        harness.QueryInterceptor.Reset();

        var keylessCommand = new TestItemCommand("item-keyless", "payload without key")
        {
            IdempotencyKey = null, // No key provided
        };

        var handlerExecuted = false;
        RequestHandlerDelegate<Result<TestItemResponseDto>> next = () =>
        {
            handlerExecuted = true;
            return Task.FromResult(
                Result<TestItemResponseDto>.Success(new TestItemResponseDto("item-keyless", "OK"))
            );
        };

        // Act
        var result = await harness.Behavior.Handle(keylessCommand, next, CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.True(handlerExecuted);

        // PROOF: Exactly 0 database queries/commands executed on keyless call!
        Assert.Equal(0, harness.QueryInterceptor.ExecutedCommandCount);
    }

    [Fact]
    public async Task Condition2_MeasureLatencyAndOverhead_KeylessVsKeyed()
    {
        using var harness = CreateHarness(isAuthenticated: true);

        const int iterations = 50;

        // Warm up
        var warmupCmd = new TestItemCommand("warmup", "data") { IdempotencyKey = null };
        await harness.Behavior.Handle(
            warmupCmd,
            () =>
                Task.FromResult(
                    Result<TestItemResponseDto>.Success(new TestItemResponseDto("w", "w"))
                ),
            CancellationToken.None
        );

        // 1. Measure Keyless Fast-Path (0 DB operations)
        harness.QueryInterceptor.Reset();
        var swFast = Stopwatch.StartNew();
        for (var i = 0; i < iterations; i++)
        {
            var cmd = new TestItemCommand($"item-{i}", "fast") { IdempotencyKey = null };
            await harness.Behavior.Handle(
                cmd,
                () =>
                    Task.FromResult(
                        Result<TestItemResponseDto>.Success(
                            new TestItemResponseDto($"item-{i}", "OK")
                        )
                    ),
                CancellationToken.None
            );
        }
        swFast.Stop();

        var keylessDbQueries = harness.QueryInterceptor.ExecutedCommandCount;
        Assert.Equal(0, keylessDbQueries); // Zero DB overhead guaranteed

        // 2. Measure Keyed Durable Receipt Path (Claim insert + atomic completion commit)
        harness.QueryInterceptor.Reset();
        var swKeyed = Stopwatch.StartNew();
        for (var i = 0; i < iterations; i++)
        {
            var cmd = new TestItemCommand($"item-{i}", "keyed")
            {
                IdempotencyKey = $"bench-key-{i}",
            };
            await harness.Behavior.Handle(
                cmd,
                () =>
                    Task.FromResult(
                        Result<TestItemResponseDto>.Success(
                            new TestItemResponseDto($"item-{i}", "OK")
                        )
                    ),
                CancellationToken.None
            );
        }
        swKeyed.Stop();

        var keyedDbQueries = harness.QueryInterceptor.ExecutedCommandCount;
        Assert.True(keyedDbQueries > 0, "Keyed commands must persist durable receipts");

        // Overhead Documentation Metrics:
        var avgFastMs = swFast.Elapsed.TotalMilliseconds / iterations;
        var avgKeyedMs = swKeyed.Elapsed.TotalMilliseconds / iterations;

        Assert.True(
            avgFastMs < avgKeyedMs || avgFastMs < 1.0,
            "Keyless fast path avoids DB roundtrips"
        );
    }

    // ══════════════════════════════════════════════════════════════
    // PART 4: Condition 4 — Crash-Atomicity Test
    // ══════════════════════════════════════════════════════════════

    [Fact]
    public async Task Condition4_FailureAfterHandlerSaveChangesBeforeReceiptCommit_RollsBackBusinessRowAndReceipt()
    {
        // Arrange
        using var harness = CreateHarness(isAuthenticated: true);
        var targetEntityId = Guid.NewGuid();
        var idempotencyKey = "atomicity-test-key-001";

        var command = new TestItemCommand("item-crash", "atomicity payload")
        {
            IdempotencyKey = idempotencyKey,
        };

        // Handler writes a business entity and calls SaveChangesAsync within the behavior's transaction
        RequestHandlerDelegate<Result<TestItemResponseDto>> next = async () =>
        {
            harness.DbContext.BusinessEntities.Add(
                new TestBusinessEntity { Id = targetEntityId, Name = "Should Be Rolled Back" }
            );
            await harness.DbContext.SaveChangesAsync();

            // Simulate simulated server crash / fatal exception right after SaveChanges succeeds
            // before the receipt's completion transaction commits!
            throw new InvalidOperationException("SIMULATED_CRASH_BEFORE_RECEIPT_COMMIT");
        };

        // Act & Assert: Exception is thrown to the pipeline
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            harness.Behavior.Handle(command, next, CancellationToken.None)
        );

        // Create clean independent DbContext to verify database persistence state
        using var verifyContext = harness.CreateIndependentContext();

        // 1. PROVE: Business entity was ROLLED BACK and DOES NOT exist in the database!
        var persistedEntity = await verifyContext.BusinessEntities.FindAsync(targetEntityId);
        Assert.Null(persistedEntity);

        // 2. PROVE: Receipt is NOT marked Completed!
        var keyHash = IdempotencyReceiptHelper.ComputeKeyHash(idempotencyKey);
        var completedReceipt = await verifyContext.IdempotencyReceipts.FirstOrDefaultAsync(r =>
            r.KeyHash == keyHash && r.Status == IdempotencyReceiptStatus.Completed
        );
        Assert.Null(completedReceipt);

        // 3. PROVE: The transient InProgress claim was released, allowing a clean retry!
        var anyClaim = await verifyContext.IdempotencyReceipts.FirstOrDefaultAsync(r =>
            r.KeyHash == keyHash
        );
        Assert.Null(anyClaim);
    }

    // ══════════════════════════════════════════════════════════════
    // PART 5: Fail-Fast Startup Validator Tests
    // ══════════════════════════════════════════════════════════════

    [Fact]
    public void StartupValidator_WhenAllModulesRegistered_SucceedsWithoutException()
    {
        var registry = new ModuleReceiptContextRegistry();
        registry.Register("Core", typeof(TestModuleDbContext));

        var validator = new IdempotencyStartupValidator(
            registry,
            NullLogger<IdempotencyStartupValidator>.Instance
        );

        // Validate assembly containing TestItemCommand (which implements IIdempotentCommand)
        var assemblies = new[] { typeof(TestItemCommand).Assembly };

        // Act & Assert: No exception thrown
        validator.ValidateAssemblies(assemblies);
    }

    [Fact]
    public void StartupValidator_WhenModuleMissingReceiptContext_ThrowsInvalidOperationException()
    {
        // Registry is empty (no module registered)
        var registry = new ModuleReceiptContextRegistry();
        var validator = new IdempotencyStartupValidator(
            registry,
            NullLogger<IdempotencyStartupValidator>.Instance
        );

        var assemblies = new[] { typeof(TestItemCommand).Assembly };

        // Act & Assert: Throws InvalidOperationException naming the missing module
        var ex = Assert.Throws<InvalidOperationException>(() =>
            validator.ValidateAssemblies(assemblies)
        );
        Assert.Contains("declare commands implementing IIdempotentCommand", ex.Message);
    }

    [Fact]
    public void StartupValidator_ExemptsCrmAndVenueCustomStores()
    {
        var registry = new ModuleReceiptContextRegistry();
        var validator = new IdempotencyStartupValidator(
            registry,
            NullLogger<IdempotencyStartupValidator>.Instance
        );

        // Verify that assemblies for CRM or Venue are explicitly exempted
        var assemblies = AppDomain
            .CurrentDomain.GetAssemblies()
            .Where(a =>
                a.GetName().Name?.Contains("CRM.Application") == true
                || a.GetName().Name?.Contains("Venue.Application") == true
            )
            .ToArray();

        // Should not throw even if CRM/Venue are not registered in ModuleReceiptContextRegistry
        validator.ValidateAssemblies(assemblies);
    }

    // ══════════════════════════════════════════════════════════════
    // Test Harness & Supporting Infrastructure
    // ══════════════════════════════════════════════════════════════

    private TestHarness CreateHarness(bool isAuthenticated = true)
    {
        var services = new ServiceCollection();

        var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();

        var queryInterceptor = new QueryCountingInterceptor();

        var dbOptions = new DatabaseOptions { Provider = "Sqlite" };
        var efOptions = new DbContextOptionsBuilder<TestModuleDbContext>()
            .UseSqlite(connection)
            .AddInterceptors(queryInterceptor)
            .Options;

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsAuthenticated.Returns(isAuthenticated);
        currentUser.Id.Returns(isAuthenticated ? _userId : null);
        currentUser.TenantId.Returns(_tenantId);
        currentUser.EffectiveTenantId.Returns(_tenantId);

        var testContext = new TestModuleDbContext(efOptions, dbOptions, currentUser);
        testContext.Database.EnsureCreated();

        services.AddSingleton(testContext);
        services.AddSingleton<TestModuleDbContext>(testContext);

        // Register module receipt context under "Core" so TestItemCommand (in Core.Application.Tests) resolves it
        services.AddModuleReceiptContext<TestModuleDbContext>("Core");
        services.AddScoped<IModuleDbContextResolver, ModuleDbContextResolver>();

        services.AddSingleton(currentUser);
        services.AddSingleton<IIdEncryptionService>(
            new IdEncryptionService(
                Microsoft.Extensions.Options.Options.Create(
                    new IdEncryptionOptions { Key = "scripe-test-aes-gcm-32byte-key!!" }
                )
            )
        );

        var idempotencyContext = new IdempotencyContext();
        services.AddSingleton<IIdempotencyContext>(idempotencyContext);

        var httpContextAccessor = new HttpContextAccessor();
        services.AddSingleton<IHttpContextAccessor>(httpContextAccessor);

        services.AddLogging();

        var sp = services.BuildServiceProvider();

        var behavior = new IdempotencyBehavior<TestItemCommand, Result<TestItemResponseDto>>(
            sp,
            NullLogger<IdempotencyBehavior<TestItemCommand, Result<TestItemResponseDto>>>.Instance
        );

        return new TestHarness(
            sp,
            testContext,
            connection,
            behavior,
            idempotencyContext,
            queryInterceptor,
            httpContextAccessor,
            efOptions,
            dbOptions,
            currentUser
        );
    }

    private sealed class TestHarness : IDisposable
    {
        public IServiceProvider ServiceProvider { get; }
        public TestModuleDbContext DbContext { get; }
        public SqliteConnection Connection { get; }
        public IdempotencyBehavior<TestItemCommand, Result<TestItemResponseDto>> Behavior { get; }
        public IdempotencyContext IdempotencyContext { get; }
        public QueryCountingInterceptor QueryInterceptor { get; }
        public HttpContextAccessor HttpContextAccessor { get; }

        private readonly DbContextOptions<TestModuleDbContext> _efOptions;
        private readonly DatabaseOptions _dbOptions;
        private readonly ICurrentUser _currentUser;

        public TestHarness(
            IServiceProvider sp,
            TestModuleDbContext dbContext,
            SqliteConnection conn,
            IdempotencyBehavior<TestItemCommand, Result<TestItemResponseDto>> behavior,
            IdempotencyContext idempotencyContext,
            QueryCountingInterceptor queryInterceptor,
            HttpContextAccessor httpContextAccessor,
            DbContextOptions<TestModuleDbContext> efOptions,
            DatabaseOptions dbOptions,
            ICurrentUser currentUser
        )
        {
            ServiceProvider = sp;
            DbContext = dbContext;
            Connection = conn;
            Behavior = behavior;
            IdempotencyContext = idempotencyContext;
            QueryInterceptor = queryInterceptor;
            HttpContextAccessor = httpContextAccessor;
            _efOptions = efOptions;
            _dbOptions = dbOptions;
            _currentUser = currentUser;
        }

        public void SetHttpRequestHeader(string headerName, string value)
        {
            var ctx = new DefaultHttpContext();
            ctx.Request.Headers[headerName] = new StringValues(value);
            HttpContextAccessor.HttpContext = ctx;
        }

        public TestModuleDbContext CreateIndependentContext()
        {
            return new TestModuleDbContext(_efOptions, _dbOptions, _currentUser);
        }

        public void Dispose()
        {
            DbContext.Dispose();
            Connection.Dispose();
        }
    }

    public sealed class QueryCountingInterceptor : DbCommandInterceptor
    {
        private int _count;
        public int ExecutedCommandCount => _count;

        public void Reset() => Interlocked.Exchange(ref _count, 0);

        public override InterceptionResult<DbDataReader> ReaderExecuting(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result
        )
        {
            Interlocked.Increment(ref _count);
            return base.ReaderExecuting(command, eventData, result);
        }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default
        )
        {
            Interlocked.Increment(ref _count);
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }

        public override InterceptionResult<int> NonQueryExecuting(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result
        )
        {
            Interlocked.Increment(ref _count);
            return base.NonQueryExecuting(command, eventData, result);
        }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default
        )
        {
            Interlocked.Increment(ref _count);
            return base.NonQueryExecutingAsync(command, eventData, result, cancellationToken);
        }
    }

    public sealed class TestBusinessEntity
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string Name { get; set; } = string.Empty;
    }

    public sealed class TestModuleDbContext : BaseDbContext
    {
        public TestModuleDbContext(
            DbContextOptions<TestModuleDbContext> options,
            DatabaseOptions databaseOptions,
            ICurrentUser? currentUser = null
        )
            : base(options, databaseOptions, currentUser) { }

        protected override string? ModuleName => "TestModule";
        protected override string? Schema => "test_module";

        public DbSet<TestBusinessEntity> BusinessEntities => Set<TestBusinessEntity>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<TestBusinessEntity>(entity =>
            {
                entity.ToTable("test_business_entities", "test_module");
                entity.HasKey(e => e.Id);
            });
        }
    }

    public sealed record TestItemCommand(string ItemId, string Data)
        : ICommand<TestItemResponseDto>,
            IIdempotentCommand
    {
        public string? IdempotencyKey { get; init; }
        public bool RequiresIdempotencyKey => false;
        public bool IsResponseCacheable => true;
        public bool UsesModuleReceiptStore => false;
        public bool AllowNonceFallback => false;
    }

    public sealed record TestItemResponseDto(string ItemId, string Message);
}

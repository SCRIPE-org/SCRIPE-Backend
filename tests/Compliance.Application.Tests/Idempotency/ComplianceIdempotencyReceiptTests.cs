using AstraFlow.Mediator;
using Compliance.Application.Commands.Consent;
using Compliance.Domain.Enums;
using Compliance.Infrastructure.Persistence;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Domain.Entities;
using Core.Infrastructure.Database;
using Core.Infrastructure.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Compliance.Application.Tests.Idempotency;

public sealed class ComplianceIdempotencyReceiptTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _userId = Guid.NewGuid();

    // ─────────────────────────────────────────────────────────────
    // Test 1: Happy Path — Claim -> Execute -> Atomic Commit
    // ─────────────────────────────────────────────────────────────
    [Fact]
    public async Task Claim_Execute_AtomicCommit_PersistsCompletedReceipt()
    {
        // Arrange
        using var harness = CreateHarness();
        var command = CreateTestConsentCommand("pilot-key-001");
        var expectedResult = Result<RecordConsentResponseDto>.Success(
            new RecordConsentResponseDto(command.SubjectId, "v1.0")
        );

        var handlerExecuted = false;
        RequestHandlerDelegate<Result<RecordConsentResponseDto>> next = () =>
        {
            handlerExecuted = true;
            return Task.FromResult(expectedResult);
        };

        // Act
        var result = await harness.Behavior.Handle(command, next, CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.True(handlerExecuted);

        var receipt = await harness.DbContext.IdempotencyReceipts.FirstOrDefaultAsync(r =>
            r.KeyHash == IdempotencyReceiptHelper.ComputeKeyHash("pilot-key-001")
        );

        Assert.NotNull(receipt);
        Assert.Equal(IdempotencyReceiptStatus.Completed, receipt!.Status);
        Assert.Equal(_tenantId, receipt.TenantId);
        Assert.True(receipt.IsEncrypted);
        Assert.NotNull(receipt.SnapshotJson);
        Assert.NotNull(receipt.CompletedAtUtc);
        Assert.True(receipt.ExpiresAtUtc > DateTime.UtcNow.AddDays(29));
    }

    // ─────────────────────────────────────────────────────────────
    // Test 2: Duplicate Key + Same Payload -> Replay Decrypted Snapshot
    // ─────────────────────────────────────────────────────────────
    [Fact]
    public async Task DuplicateKey_SamePayload_ReplaysDecryptedSnapshot_WithReplaySignal()
    {
        // Arrange
        using var harness = CreateHarness();
        var command = CreateTestConsentCommand("pilot-key-002");
        var expectedResponse = new RecordConsentResponseDto(command.SubjectId, "v1.0");

        var executionCount = 0;
        RequestHandlerDelegate<Result<RecordConsentResponseDto>> next = () =>
        {
            executionCount++;
            return Task.FromResult(Result<RecordConsentResponseDto>.Success(expectedResponse));
        };

        // Act 1: Initial call
        var firstResult = await harness.Behavior.Handle(command, next, CancellationToken.None);
        Assert.True(firstResult.IsSuccess);
        Assert.Equal(1, executionCount);

        // Act 2: Replay call with identical key & payload
        harness.IdempotencyContext.MarkReplay(false);
        var replayedResult = await harness.Behavior.Handle(command, next, CancellationToken.None);

        // Assert
        Assert.True(replayedResult.IsSuccess);
        Assert.Equal(1, executionCount); // Handler must NOT execute second time
        Assert.True(replayedResult.IsReplay());
        Assert.True(harness.IdempotencyContext.IsReplay);
        Assert.NotNull(replayedResult.Value);
        Assert.Equal(command.SubjectId, replayedResult.Value!.SubjectId);
        Assert.Equal("v1.0", replayedResult.Value.ConsentVersion);
    }

    // ─────────────────────────────────────────────────────────────
    // Test 3: Duplicate Key + Modified Payload -> 409 Payload Mismatch
    // ─────────────────────────────────────────────────────────────
    [Fact]
    public async Task DuplicateKey_PayloadMismatch_Returns409Conflict()
    {
        // Arrange
        using var harness = CreateHarness();
        var command1 = CreateTestConsentCommand("pilot-key-003", action: ConsentAction.Granted);
        var command2 = CreateTestConsentCommand("pilot-key-003", action: ConsentAction.Withdrawn); // Different payload!

        var executionCount = 0;
        RequestHandlerDelegate<Result<RecordConsentResponseDto>> next = () =>
        {
            executionCount++;
            return Task.FromResult(
                Result<RecordConsentResponseDto>.Success(
                    new RecordConsentResponseDto(command1.SubjectId, "v1.0")
                )
            );
        };

        // Act 1: Initial execution
        var firstResult = await harness.Behavior.Handle(command1, next, CancellationToken.None);
        Assert.True(firstResult.IsSuccess);
        Assert.Equal(1, executionCount);

        // Act 2: Replay with modified payload
        var secondResult = await harness.Behavior.Handle(command2, next, CancellationToken.None);

        // Assert
        Assert.False(secondResult.IsSuccess);
        Assert.Equal(1, executionCount); // Handler not invoked on mismatch
        Assert.Equal("idempotency.payload_mismatch", secondResult.Error.Code);
    }

    // ─────────────────────────────────────────────────────────────
    // Test 4: Concurrent Race -> Active Lease Returns 409 InProgress
    // ─────────────────────────────────────────────────────────────
    [Fact]
    public async Task ConcurrentRace_InProgressLease_Returns409InProgress()
    {
        // Arrange
        using var harness = CreateHarness();
        var command = CreateTestConsentCommand("pilot-key-004");
        var keyHash = IdempotencyReceiptHelper.ComputeKeyHash("pilot-key-004");
        var payloadHash = IdempotencyReceiptHelper.ComputePayloadHash(command);
        var actorKey = IdempotencyReceiptHelper.ComputeKeyHash("user:" + _userId.ToString("D"));

        // Simulate an active in-progress claim by another worker
        harness.DbContext.IdempotencyReceipts.Add(
            new ModuleIdempotencyReceipt
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                ActorKey = actorKey,
                Operation = typeof(RecordConsentCommand).FullName!,
                KeyHash = keyHash,
                PayloadHash = payloadHash,
                Status = IdempotencyReceiptStatus.InProgress,
                CreatedAtUtc = DateTime.UtcNow,
                LeaseExpiresAtUtc = DateTime.UtcNow.AddMinutes(2),
                ExpiresAtUtc = DateTime.UtcNow.AddDays(30),
            }
        );
        await harness.DbContext.SaveChangesAsync();

        var handlerExecuted = false;
        RequestHandlerDelegate<Result<RecordConsentResponseDto>> next = () =>
        {
            handlerExecuted = true;
            return Task.FromResult(
                Result<RecordConsentResponseDto>.Success(
                    new RecordConsentResponseDto(command.SubjectId, "v1.0")
                )
            );
        };

        // Act
        var result = await harness.Behavior.Handle(command, next, CancellationToken.None);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.False(handlerExecuted);
        Assert.Equal("idempotency.in_progress", result.Error.Code);
    }

    // ─────────────────────────────────────────────────────────────
    // Test 5: Anonymous Caller Isolation (Per-Flow Subject Scoping)
    // ─────────────────────────────────────────────────────────────
    [Fact]
    public async Task Anonymous_DifferentSubjects_AreIsolated_AndDoNotCollide()
    {
        // Arrange
        using var harness = CreateHarness(isAuthenticated: false); // Anonymous caller
        var sharedIdempotencyKey = "shared-anon-key-001";

        var subjectA = Guid.NewGuid();
        var subjectB = Guid.NewGuid();

        var commandA = CreateTestConsentCommand(sharedIdempotencyKey, subjectId: subjectA);
        var commandB = CreateTestConsentCommand(sharedIdempotencyKey, subjectId: subjectB);

        var handlerACalled = false;
        var handlerBCalled = false;

        RequestHandlerDelegate<Result<RecordConsentResponseDto>> nextA = () =>
        {
            handlerACalled = true;
            return Task.FromResult(
                Result<RecordConsentResponseDto>.Success(
                    new RecordConsentResponseDto(subjectA, "v1.0")
                )
            );
        };

        RequestHandlerDelegate<Result<RecordConsentResponseDto>> nextB = () =>
        {
            handlerBCalled = true;
            return Task.FromResult(
                Result<RecordConsentResponseDto>.Success(
                    new RecordConsentResponseDto(subjectB, "v1.0")
                )
            );
        };

        // Act: Caller A executes with key
        var resultA = await harness.Behavior.Handle(commandA, nextA, CancellationToken.None);
        Assert.True(resultA.IsSuccess);
        Assert.True(handlerACalled);

        // Act: Caller B executes with SAME key but DIFFERENT subject
        var resultB = await harness.Behavior.Handle(commandB, nextB, CancellationToken.None);
        Assert.True(resultB.IsSuccess);
        Assert.True(handlerBCalled); // Caller B must execute independently!

        // Assert: Both receipts exist in DB with different ActorKeys
        var receipts = await harness
            .DbContext.IdempotencyReceipts.Where(r =>
                r.KeyHash == IdempotencyReceiptHelper.ComputeKeyHash(sharedIdempotencyKey)
            )
            .ToListAsync();

        Assert.Equal(2, receipts.Count);
        Assert.NotEqual(receipts[0].ActorKey, receipts[1].ActorKey);
    }

    // ─────────────────────────────────────────────────────────────
    // Test 6: NonReplayable State in Durable Store (IContainsSecretsInResponse)
    // ─────────────────────────────────────────────────────────────
    [Fact]
    public async Task NonReplayable_SecretsInResponse_StoredAsNonReplayable_AndReturns409()
    {
        // Arrange
        using var harness = CreateHarness();
        var secretCommand = new TestSecretCommand("secret-key-001", "admin@scripe.com");

        var secretBehavior = new IdempotencyBehavior<
            TestSecretCommand,
            Result<SecretTokenResponseDto>
        >(
            harness.ServiceProvider,
            NullLogger<
                IdempotencyBehavior<TestSecretCommand, Result<SecretTokenResponseDto>>
            >.Instance
        );

        var executionCount = 0;
        RequestHandlerDelegate<Result<SecretTokenResponseDto>> next = () =>
        {
            executionCount++;
            return Task.FromResult(
                Result<SecretTokenResponseDto>.Success(
                    new SecretTokenResponseDto("jwt.super.secret.token")
                )
            );
        };

        // Act 1: Initial execution
        var firstResult = await secretBehavior.Handle(secretCommand, next, CancellationToken.None);
        Assert.True(firstResult.IsSuccess);
        Assert.Equal(1, executionCount);
        Assert.Equal("jwt.super.secret.token", firstResult.Value!.Token);

        // Assert: Stored in durable receipt store with Status == NonReplayable and SnapshotJson == null
        var keyHash = IdempotencyReceiptHelper.ComputeKeyHash("secret-key-001");
        var receipt = await harness.DbContext.IdempotencyReceipts.FirstOrDefaultAsync(r =>
            r.KeyHash == keyHash
        );
        Assert.NotNull(receipt);
        Assert.Equal(IdempotencyReceiptStatus.NonReplayable, receipt!.Status);
        Assert.Null(receipt.SnapshotJson); // Token must NEVER be persisted in durable store!

        // Act 2: Second request arrives with identical key
        var secondResult = await secretBehavior.Handle(secretCommand, next, CancellationToken.None);

        // Assert: Second request returns HTTP 409 Conflict with non-replayable error code
        Assert.False(secondResult.IsSuccess);
        Assert.Equal(1, executionCount); // Handler not invoked
        Assert.Equal("idempotency.non_replayable_secret", secondResult.Error.Code);
    }

    // ─────────────────────────────────────────────────────────────
    // Test 7: Handler Failure Releases Claim -> Allows Clean Retry
    // ─────────────────────────────────────────────────────────────
    [Fact]
    public async Task HandlerFailure_ReleasesClaim_AllowsCleanRetry()
    {
        // Arrange
        using var harness = CreateHarness();
        var command = CreateTestConsentCommand("retry-key-001");
        var keyHash = IdempotencyReceiptHelper.ComputeKeyHash("retry-key-001");

        var attempts = 0;
        RequestHandlerDelegate<Result<RecordConsentResponseDto>> next = () =>
        {
            attempts++;
            if (attempts == 1)
            {
                // First attempt returns business failure
                return Task.FromResult(
                    Result.Failure<RecordConsentResponseDto>(
                        Error.Validation("invalid.data", "Invalid version")
                    )
                );
            }
            return Task.FromResult(
                Result<RecordConsentResponseDto>.Success(
                    new RecordConsentResponseDto(command.SubjectId, "v1.0")
                )
            );
        };

        // Act 1: Attempt 1 fails
        var firstResult = await harness.Behavior.Handle(command, next, CancellationToken.None);
        Assert.False(firstResult.IsSuccess);
        Assert.Equal(1, attempts);

        // Assert 1: Claim must be released (deleted from DB), NOT left in InProgress or Completed
        var claimAfterFailure = await harness.DbContext.IdempotencyReceipts.FirstOrDefaultAsync(r =>
            r.KeyHash == keyHash
        );
        Assert.Null(claimAfterFailure);

        // Act 2: Retry with the same key now succeeds cleanly
        var secondResult = await harness.Behavior.Handle(command, next, CancellationToken.None);
        Assert.True(secondResult.IsSuccess);
        Assert.Equal(2, attempts);

        // Assert 2: Stored receipt is now Completed
        var receiptAfterSuccess = await harness.DbContext.IdempotencyReceipts.FirstOrDefaultAsync(
            r => r.KeyHash == keyHash
        );
        Assert.NotNull(receiptAfterSuccess);
        Assert.Equal(IdempotencyReceiptStatus.Completed, receiptAfterSuccess!.Status);
    }

    // ─────────────────────────────────────────────────────────────
    // Test 8: Real SQLite Compound Unique Index Enforcement
    // ─────────────────────────────────────────────────────────────
    [Fact]
    public async Task SQLite_RealUniqueIndex_RejectsDuplicateClaim()
    {
        // Arrange: In-memory SQLite connection exercising real unique index
        using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<TestComplianceDbContext>()
            .UseSqlite(connection)
            .Options;

        var dbOptions = new DatabaseOptions { Provider = "Sqlite" };
        using var context = new TestComplianceDbContext(options, dbOptions);
        await context.Database.EnsureCreatedAsync();

        var tenantId = Guid.NewGuid();
        var actorKey = IdempotencyReceiptHelper.ComputeKeyHash("user:123");
        var operation = "TestOperation";
        var keyHash = IdempotencyReceiptHelper.ComputeKeyHash("sqlite-unique-key");

        // Insert first receipt
        context.IdempotencyReceipts.Add(
            new ModuleIdempotencyReceipt
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                ActorKey = actorKey,
                Operation = operation,
                KeyHash = keyHash,
                PayloadHash = "hash1",
                Status = IdempotencyReceiptStatus.InProgress,
                CreatedAtUtc = DateTime.UtcNow,
                ExpiresAtUtc = DateTime.UtcNow.AddDays(30),
            }
        );
        await context.SaveChangesAsync();

        // Act & Assert: Attempt to insert duplicate (TenantId, ActorKey, Operation, KeyHash)
        context.IdempotencyReceipts.Add(
            new ModuleIdempotencyReceipt
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                ActorKey = actorKey,
                Operation = operation,
                KeyHash = keyHash,
                PayloadHash = "hash2",
                Status = IdempotencyReceiptStatus.InProgress,
                CreatedAtUtc = DateTime.UtcNow,
                ExpiresAtUtc = DateTime.UtcNow.AddDays(30),
            }
        );

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        Assert.NotNull(ex.InnerException);
        Assert.Contains(
            "UNIQUE constraint failed",
            ex.InnerException!.Message,
            StringComparison.OrdinalIgnoreCase
        );
    }

    // ─────────────────────────────────────────────────────────────
    // Test Helpers & Harness
    // ─────────────────────────────────────────────────────────────

    private RecordConsentCommand CreateTestConsentCommand(
        string idempotencyKey,
        ConsentAction action = ConsentAction.Granted,
        Guid? subjectId = null
    )
    {
        return new RecordConsentCommand(
            TenantId: _tenantId,
            SubjectType: SubjectType.CustomerAccount,
            SubjectId: subjectId ?? Guid.NewGuid(),
            PurposeId: Guid.NewGuid(),
            Action: action,
            ConsentVersion: "v1.0",
            IpAddress: "127.0.0.1",
            UserAgent: "Pilot-Tests/1.0",
            CollectionMethod: "WebForm"
        )
        {
            IdempotencyKey = idempotencyKey,
        };
    }

    private TestHarness CreateHarness(bool isAuthenticated = true)
    {
        var services = new ServiceCollection();

        var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();

        var dbOptions = new DatabaseOptions { Provider = "Sqlite" };
        var efOptions = new DbContextOptionsBuilder<TestComplianceDbContext>()
            .UseSqlite(connection)
            .Options;

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsAuthenticated.Returns(isAuthenticated);
        currentUser.Id.Returns(isAuthenticated ? _userId : null);
        currentUser.TenantId.Returns(_tenantId);
        currentUser.EffectiveTenantId.Returns(_tenantId);

        var testContext = new TestComplianceDbContext(efOptions, dbOptions, currentUser);
        testContext.Database.EnsureCreated();

        services.AddSingleton(testContext);
        services.AddSingleton<ComplianceDbContext>(testContext);

        // Register module receipt context for Compliance
        services.AddModuleReceiptContext<ComplianceDbContext>("Compliance");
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

        services.AddLogging();

        var sp = services.BuildServiceProvider();

        var behavior = new IdempotencyBehavior<
            RecordConsentCommand,
            Result<RecordConsentResponseDto>
        >(
            sp,
            NullLogger<
                IdempotencyBehavior<RecordConsentCommand, Result<RecordConsentResponseDto>>
            >.Instance
        );

        return new TestHarness(sp, testContext, connection, behavior, idempotencyContext);
    }

    private sealed class TestHarness : IDisposable
    {
        public IServiceProvider ServiceProvider { get; }
        public TestComplianceDbContext DbContext { get; }
        public SqliteConnection Connection { get; }
        public IdempotencyBehavior<
            RecordConsentCommand,
            Result<RecordConsentResponseDto>
        > Behavior { get; }
        public IdempotencyContext IdempotencyContext { get; }

        public TestHarness(
            IServiceProvider serviceProvider,
            TestComplianceDbContext dbContext,
            SqliteConnection connection,
            IdempotencyBehavior<RecordConsentCommand, Result<RecordConsentResponseDto>> behavior,
            IdempotencyContext idempotencyContext
        )
        {
            ServiceProvider = serviceProvider;
            DbContext = dbContext;
            Connection = connection;
            Behavior = behavior;
            IdempotencyContext = idempotencyContext;
        }

        public void Dispose()
        {
            DbContext.Dispose();
            Connection.Dispose();
        }
    }
}

public sealed record RecordConsentResponseDto(Guid SubjectId, string ConsentVersion);

public sealed record SecretTokenResponseDto(string Token);

public sealed record TestSecretCommand(string? IdempotencyKey, string Email)
    : ICommand,
        IIdempotentCommand,
        IContainsSecretsInResponse
{
    public string? IdempotencyKey { get; init; } = IdempotencyKey;
}

public sealed class TestComplianceDbContext : ComplianceDbContext
{
    public TestComplianceDbContext(
        DbContextOptions options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null
    )
        : base(options, databaseOptions, currentUser) { }
}

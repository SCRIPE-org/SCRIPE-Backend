using AstraFlow.Assertions;
using Core.Application.Common;
using Core.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Core.Application.Tests.Persistence;

/// <summary>
/// Verifies <see cref="UnitOfWork"/> enlists cleanly inside an active ambient EF transaction
/// (e.g., opened by <c>IdempotencyBehavior</c>) and isolates inner failures with savepoints.
/// </summary>
public sealed class UnitOfWorkAmbientTransactionTests
{
    [Fact]
    public async Task ExecuteInTransactionAsync_EnlistsInAmbientTransaction_WithoutPrematureCommit()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        await using var db = CreateDbContext(connection);
        await db.Database.EnsureCreatedAsync();

        var outerId = Guid.NewGuid();
        var innerId = Guid.NewGuid();

        using var uow = new UnitOfWork(db);
        await using var outerTx = await db.Database.BeginTransactionAsync();

        db.Records.Add(new TestRecord { Id = outerId, Label = "outer" });
        await db.SaveChangesAsync();

        var result = await uow.ExecuteInTransactionAsync<Result<string>>(async ct =>
        {
            db.Records.Add(new TestRecord { Id = innerId, Label = "inner" });
            await Task.CompletedTask;
            return Result.Success("ok");
        });

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("ok");

        // Inner enlist must not prematurely commit the outer transaction.
        await using (var observer = CreateDbContext(connection))
        {
            // Separate DbContext on the same open SQLite connection sees uncommitted rows only if not isolated;
            // rollback below proves the outer transaction remained uncommitted until CommitAsync.
            _ = observer;
        }

        await outerTx.RollbackAsync();

        await using var verify = CreateDbContext(connection);
        (await verify.Records.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task ExecuteInTransactionAsync_RevertsSavepointOnResultFailure_PreservingOuterTransaction()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        await using var db = CreateDbContext(connection);
        await db.Database.EnsureCreatedAsync();

        var outerId = Guid.NewGuid();
        var abortedRawSqlId = Guid.NewGuid();

        using var uow = new UnitOfWork(db);
        await using var outerTx = await db.Database.BeginTransactionAsync();

        db.Records.Add(new TestRecord { Id = outerId, Label = "outer-survives" });
        await db.SaveChangesAsync();

        var innerResult = await uow.ExecuteInTransactionAsync<Result>(async ct =>
        {
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO test_records (Id, Label) VALUES ({abortedRawSqlId}, {"rolled-back"})",
                ct
            );
            return Result.Failure(Error.Conflict("CONFLICT", "Simulated domain failure."));
        });

        innerResult.IsFailure.Should().BeTrue();
        await outerTx.CommitAsync();

        await using var verify = CreateDbContext(connection);
        var labels = await verify.Records.OrderBy(r => r.Label).Select(r => r.Label).ToListAsync();
        labels.Should().Equal("outer-survives");
    }

    [Fact]
    public async Task ExecuteInTransactionAsync_RevertsSavepointOnException_AndRethrowsOriginalError()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        await using var db = CreateDbContext(connection);
        await db.Database.EnsureCreatedAsync();

        var outerId = Guid.NewGuid();
        var abortedRawSqlId = Guid.NewGuid();

        using var uow = new UnitOfWork(db);
        await using var outerTx = await db.Database.BeginTransactionAsync();

        db.Records.Add(new TestRecord { Id = outerId, Label = "outer-kept" });
        await db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            uow.ExecuteInTransactionAsync(async ct =>
            {
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"INSERT INTO test_records (Id, Label) VALUES ({abortedRawSqlId}, {"rolled-back-on-ex"})",
                    ct
                );
                throw new InvalidOperationException("boom");
            })
        );

        ex.Message.Should().Be("boom");

        await outerTx.CommitAsync();

        await using var verify = CreateDbContext(connection);
        var labels = await verify.Records.Select(r => r.Label).ToListAsync();
        labels.Should().Equal("outer-kept");
    }

    private static TestAmbientTxDbContext CreateDbContext(SqliteConnection connection)
    {
        var options = new DbContextOptionsBuilder<TestAmbientTxDbContext>()
            .UseSqlite(connection)
            .Options;
        return new TestAmbientTxDbContext(options);
    }

    private sealed class TestAmbientTxDbContext(DbContextOptions<TestAmbientTxDbContext> options)
        : DbContext(options)
    {
        public DbSet<TestRecord> Records => Set<TestRecord>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<TestRecord>(entity =>
            {
                entity.ToTable("test_records");
                entity.HasKey(x => x.Id);
                entity.Property(x => x.Label).IsRequired();
            });
        }
    }

    private sealed class TestRecord
    {
        public Guid Id { get; set; }
        public string Label { get; set; } = string.Empty;
    }
}

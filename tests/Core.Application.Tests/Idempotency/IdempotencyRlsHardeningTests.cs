using System.Data.Common;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.RowLevelSecurity;
using Core.Domain.Entities;
using Core.Domain.Exceptions;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.Database;
using Core.Infrastructure.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Core.Application.Tests.Idempotency;

/// <summary>
/// Regression tests ensuring <see cref="IdempotencyBehavior{TRequest,TResponse}"/> elevates
/// anonymous receipt persistence strictly outside <c>next()</c> and never swallows RLS isolation
/// failures into <c>409 Conflict</c>.
/// </summary>
public sealed class IdempotencyRlsHardeningTests
{
    [Fact]
    public async Task AnonymousCommand_ElevatesReceiptPersistence_WithoutElevatingHandlerExecution()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsAuthenticated.Returns(false);

        var activeElevationDepth = 0;
        var beginCount = 0;
        var elevation = Substitute.For<IRlsElevationScope>();
        elevation
            .Begin(RlsElevationReason.PreAuthLookup, Arg.Any<string>())
            .Returns(_ =>
            {
                Interlocked.Increment(ref beginCount);
                Interlocked.Increment(ref activeElevationDepth);
                return new ScopeTracker(() => Interlocked.Decrement(ref activeElevationDepth));
            });

        var dbOptions = new DatabaseOptions { Provider = "Sqlite" };
        var efOptions =
            new DbContextOptionsBuilder<IdempotencyConditionsTests.TestModuleDbContext>()
                .UseSqlite(connection)
                .Options;
        await using var dbContext = new IdempotencyConditionsTests.TestModuleDbContext(
            efOptions,
            dbOptions,
            currentUser
        );
        await dbContext.Database.EnsureCreatedAsync();

        var services = new ServiceCollection();
        services.AddSingleton(dbContext);
        services.AddModuleReceiptContext<IdempotencyConditionsTests.TestModuleDbContext>("Core");
        services.AddScoped<IModuleDbContextResolver, ModuleDbContextResolver>();
        services.AddSingleton(currentUser);
        services.AddSingleton(elevation);
        services.AddSingleton<IIdempotencyContext>(new IdempotencyContext());
        services.AddSingleton<IHttpContextAccessor>(new HttpContextAccessor());
        services.AddLogging();

        using var sp = services.BuildServiceProvider();
        var behavior = new IdempotencyBehavior<
            IdempotencyConditionsTests.TestItemCommand,
            Result<IdempotencyConditionsTests.TestItemResponseDto>
        >(
            sp,
            NullLogger<
                IdempotencyBehavior<
                    IdempotencyConditionsTests.TestItemCommand,
                    Result<IdempotencyConditionsTests.TestItemResponseDto>
                >
            >.Instance
        );

        var depthDuringHandler = -1;
        var result = await behavior.Handle(
            new IdempotencyConditionsTests.TestItemCommand("anon-1", "payload")
            {
                IdempotencyKey = "anon-rls-key-1",
            },
            () =>
            {
                depthDuringHandler = Volatile.Read(ref activeElevationDepth);
                return Task.FromResult(
                    Result<IdempotencyConditionsTests.TestItemResponseDto>.Success(
                        new IdempotencyConditionsTests.TestItemResponseDto("anon-1", "ok")
                    )
                );
            },
            CancellationToken.None
        );

        Assert.True(result.IsSuccess);
        Assert.True(beginCount >= 2);
        Assert.Equal(0, depthDuringHandler);
        Assert.Equal(0, Volatile.Read(ref activeElevationDepth));
    }

    [Fact]
    public async Task ClaimFailureWithTenantIsolationViolation_IsRethrownInsteadOfConflict()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();

        var tenantId = Guid.NewGuid();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsAuthenticated.Returns(true);
        currentUser.Id.Returns(Guid.NewGuid());
        currentUser.TenantId.Returns(tenantId);
        currentUser.EffectiveTenantId.Returns(tenantId);

        var throwingInterceptor = new ThrowingReceiptSaveInterceptor(() =>
            new TenantIsolationViolationException(
                "Simulated RLS policy violation during receipt insert.",
                nameof(ModuleIdempotencyReceipt),
                "Insert",
                tenantId,
                tenantId
            )
        );

        var dbOptions = new DatabaseOptions { Provider = "Sqlite" };
        var efOptions =
            new DbContextOptionsBuilder<IdempotencyConditionsTests.TestModuleDbContext>()
                .UseSqlite(connection)
                .AddInterceptors(throwingInterceptor)
                .Options;
        await using var dbContext = new IdempotencyConditionsTests.TestModuleDbContext(
            efOptions,
            dbOptions,
            currentUser
        );
        await dbContext.Database.EnsureCreatedAsync();

        var services = new ServiceCollection();
        services.AddSingleton(dbContext);
        services.AddModuleReceiptContext<IdempotencyConditionsTests.TestModuleDbContext>("Core");
        services.AddScoped<IModuleDbContextResolver, ModuleDbContextResolver>();
        services.AddSingleton(currentUser);
        services.AddSingleton<IIdempotencyContext>(new IdempotencyContext());
        services.AddSingleton<IHttpContextAccessor>(new HttpContextAccessor());
        services.AddLogging();

        using var sp = services.BuildServiceProvider();
        var behavior = new IdempotencyBehavior<
            IdempotencyConditionsTests.TestItemCommand,
            Result<IdempotencyConditionsTests.TestItemResponseDto>
        >(
            sp,
            NullLogger<
                IdempotencyBehavior<
                    IdempotencyConditionsTests.TestItemCommand,
                    Result<IdempotencyConditionsTests.TestItemResponseDto>
                >
            >.Instance
        );

        await Assert.ThrowsAsync<TenantIsolationViolationException>(() =>
            behavior.Handle(
                new IdempotencyConditionsTests.TestItemCommand("rls-1", "payload")
                {
                    IdempotencyKey = "rls-isolation-key",
                },
                () =>
                    Task.FromResult(
                        Result<IdempotencyConditionsTests.TestItemResponseDto>.Success(
                            new IdempotencyConditionsTests.TestItemResponseDto("rls-1", "ok")
                        )
                    ),
                CancellationToken.None
            )
        );
    }

    [Fact]
    public async Task ClaimFailureWithPostgresRls42501_IsRethrownInsteadOfConflict()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();

        var tenantId = Guid.NewGuid();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsAuthenticated.Returns(true);
        currentUser.Id.Returns(Guid.NewGuid());
        currentUser.TenantId.Returns(tenantId);
        currentUser.EffectiveTenantId.Returns(tenantId);

        var throwingInterceptor = new ThrowingReceiptSaveInterceptor(() =>
            new DbUpdateException(
                "new row violates row-level security policy",
                new FakePostgresRlsException("42501")
            )
        );

        var dbOptions = new DatabaseOptions { Provider = "Sqlite" };
        var efOptions =
            new DbContextOptionsBuilder<IdempotencyConditionsTests.TestModuleDbContext>()
                .UseSqlite(connection)
                .AddInterceptors(throwingInterceptor)
                .Options;
        await using var dbContext = new IdempotencyConditionsTests.TestModuleDbContext(
            efOptions,
            dbOptions,
            currentUser
        );
        await dbContext.Database.EnsureCreatedAsync();

        var services = new ServiceCollection();
        services.AddSingleton(dbContext);
        services.AddModuleReceiptContext<IdempotencyConditionsTests.TestModuleDbContext>("Core");
        services.AddScoped<IModuleDbContextResolver, ModuleDbContextResolver>();
        services.AddSingleton(currentUser);
        services.AddSingleton<IIdempotencyContext>(new IdempotencyContext());
        services.AddSingleton<IHttpContextAccessor>(new HttpContextAccessor());
        services.AddLogging();

        using var sp = services.BuildServiceProvider();
        var behavior = new IdempotencyBehavior<
            IdempotencyConditionsTests.TestItemCommand,
            Result<IdempotencyConditionsTests.TestItemResponseDto>
        >(
            sp,
            NullLogger<
                IdempotencyBehavior<
                    IdempotencyConditionsTests.TestItemCommand,
                    Result<IdempotencyConditionsTests.TestItemResponseDto>
                >
            >.Instance
        );

        await Assert.ThrowsAsync<DbUpdateException>(() =>
            behavior.Handle(
                new IdempotencyConditionsTests.TestItemCommand("rls-pg", "payload")
                {
                    IdempotencyKey = "rls-pg-42501-key",
                },
                () =>
                    Task.FromResult(
                        Result<IdempotencyConditionsTests.TestItemResponseDto>.Success(
                            new IdempotencyConditionsTests.TestItemResponseDto("rls-pg", "ok")
                        )
                    ),
                CancellationToken.None
            )
        );
    }

    private sealed class ScopeTracker(Action onDispose) : IDisposable
    {
        public void Dispose() => onDispose();
    }

    private sealed class ThrowingReceiptSaveInterceptor(Func<Exception> exceptionFactory)
        : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default
        )
        {
            throw exceptionFactory();
        }
    }

    private sealed class FakePostgresRlsException(string sqlState)
        : DbException("new row violates row-level security policy")
    {
        public override string? SqlState { get; } = sqlState;
    }
}

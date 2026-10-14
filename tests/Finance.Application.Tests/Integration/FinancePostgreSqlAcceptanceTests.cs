using System.Net;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Database;
using Finance.Application.Authorization;
using Finance.Application.Commands;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Finance.Infrastructure.Persistence;
using Finance.Infrastructure.Persistence.Repositories;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using NSubstitute;
using TestCommon.Authorization;

namespace Finance.Application.Tests.Integration;

/// <summary>
/// PostgreSQL-only proof for Finance payment idempotency. This test is opt-in through the
/// already-approved loopback scratch connection and never starts Testcontainers or reads the
/// development database directly.
/// </summary>
public sealed class FinancePostgreSqlAcceptanceTests
{
    [PostgreSqlScratchFact]
    public async Task RecordPayment_ConcurrentReplayAndPayloadConflict_AreDurableAndAtomic()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var payerId = Guid.NewGuid();
        var actorId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var samePayloadKey = $"pg-same-{Guid.NewGuid():N}";
        var changedPayloadKey = $"pg-change-{Guid.NewGuid():N}";

        await using (var migrationContext = CreateContext(connectionString, CurrentUser(tenantId)))
        {
            await migrationContext.Database.MigrateAsync();
        }

        try
        {
            var samePayloadResults = await RacePaymentRequestsAsync(
                connectionString,
                tenantId,
                payerId,
                samePayloadKey,
                amountA: 75m,
                amountB: 75m);

            samePayloadResults.Count(result => result.IsSuccess).Should().Be(2);
            samePayloadResults.Count(result => result.IsSuccess && result.Value.WasIdempotentReplay)
                .Should().Be(1);

            var changedPayloadResults = await RacePaymentRequestsAsync(
                connectionString,
                tenantId,
                payerId,
                changedPayloadKey,
                amountA: 80m,
                amountB: 81m);

            changedPayloadResults.Count(result => result.IsSuccess).Should().Be(1);
            var conflict = changedPayloadResults.Single(result => result.IsFailure);
            conflict.Error.Code.Should().Be(ErrorCodes.OperationConflict);

            await using var verifyContext = CreateContext(connectionString, CurrentUser(tenantId));
            var rows = await verifyContext.RecordedPayments.IgnoreQueryFilters()
                .Where(payment => payment.IdempotencyKey == samePayloadKey ||
                                  payment.IdempotencyKey == changedPayloadKey)
                .ToListAsync();
            rows.Should().HaveCount(2);
            rows.Single(payment => payment.IdempotencyKey == samePayloadKey).Amount.Should().Be(75m);
            rows.Single(payment => payment.IdempotencyKey == changedPayloadKey).Amount
                .Should().BeOneOf(80m, 81m);

            var replay = await HandlePaymentAsync(
                connectionString, tenantId, payerId, samePayloadKey, 75m);
            replay.IsSuccess.Should().BeTrue();
            replay.Value.WasIdempotentReplay.Should().BeTrue();

            var changedRetry = await HandlePaymentAsync(
                connectionString, tenantId, payerId, samePayloadKey, 76m);
            changedRetry.IsFailure.Should().BeTrue();
            changedRetry.Error.Code.Should().Be(ErrorCodes.OperationConflict);
        }
        finally
        {
            await RemoveTestPaymentAsync(connectionString, tenantId, samePayloadKey);
            await RemoveTestPaymentAsync(connectionString, tenantId, changedPayloadKey);
        }
    }

    private static async Task<IReadOnlyList<Result<global::Finance.Application.DTOs.RecordedPaymentResponse>>>
        RacePaymentRequestsAsync(
            string connectionString,
            Guid tenantId,
            Guid payerId,
            string idempotencyKey,
            decimal amountA,
            decimal amountB)
    {
        var barrier = new BothSavesBarrier(expectedArrivals: 2);
        await using var contextA = CreateContext(connectionString, CurrentUser(tenantId), barrier);
        await using var contextB = CreateContext(connectionString, CurrentUser(tenantId), barrier);

        var handlerA = BuildHandler(contextA, tenantId, payerId);
        var handlerB = BuildHandler(contextB, tenantId, payerId);
        var commandA = Command(payerId, idempotencyKey, amountA);
        var commandB = Command(payerId, idempotencyKey, amountB);

        var taskA = handlerA.Handle(commandA, CancellationToken.None);
        var taskB = handlerB.Handle(commandB, CancellationToken.None);
        return await Task.WhenAll(taskA, taskB);
    }

    private static async Task<Result<global::Finance.Application.DTOs.RecordedPaymentResponse>> HandlePaymentAsync(
        string connectionString,
        Guid tenantId,
        Guid payerId,
        string idempotencyKey,
        decimal amount)
    {
        await using var context = CreateContext(connectionString, CurrentUser(tenantId));
        return await BuildHandler(context, tenantId, payerId)
            .Handle(Command(payerId, idempotencyKey, amount), CancellationToken.None);
    }

    private static RecordExternalPaymentCommandHandler BuildHandler(
        PostgreSqlFinanceDbContext context,
        Guid tenantId,
        Guid payerId)
    {
        var currentUser = CurrentUser(tenantId);
        var parties = Substitute.For<IPartyReader>();
        parties.GetByIdAsync(tenantId, payerId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Success(new PartySummary(payerId, tenantId, "Synthetic payer"))));

        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns("localized");

        return new RecordExternalPaymentCommandHandler(
            new RecordedPaymentRepository(context),
            new FinanceUnitOfWork(context),
            currentUser,
            new TestIdEncryptionService(),
            parties,
            new FinanceOperationalScopeGuard(
                currentUser,
                Substitute.For<IFacilityResourceProfileReader>(),
                Substitute.For<IOperationalScopeAccessResolver>()),
            localizer,
            NullLogger<RecordExternalPaymentCommandHandler>.Instance);
    }

    private static RecordExternalPaymentCommand Command(Guid payerId, string key, decimal amount) => new(
        payerId.ToString("D"), null, null, null, PaymentMethod.Cash, "USD", amount, key, "test-reference", "test-reason");

    private static FakeCurrentUser CurrentUser(Guid tenantId) =>
        FakeCurrentUser.Authenticated()
            .WithUsername("finance-postgresql-acceptance")
            .ForTenant(tenantId)
            .WithPermissions("finance.payments.create");

    private static PostgreSqlFinanceDbContext CreateContext(
        string connectionString,
        ICurrentUser currentUser,
        SaveChangesInterceptor? interceptor = null)
    {
        var optionsBuilder = new DbContextOptionsBuilder<PostgreSqlFinanceDbContext>()
            .UseNpgsql(connectionString);
        if (interceptor is not null)
        {
            optionsBuilder.AddInterceptors(interceptor);
        }

        return new PostgreSqlFinanceDbContext(
            optionsBuilder.Options,
            new DatabaseOptions { Provider = "PostgreSql", ConnectionString = connectionString },
            currentUser);
    }

    private static async Task RemoveTestPaymentAsync(string connectionString, Guid tenantId, string key)
    {
        await using var context = CreateContext(connectionString, CurrentUser(tenantId));
        await context.RecordedPayments.IgnoreQueryFilters()
            .Where(row => row.TenantId == tenantId && row.IdempotencyKey == key)
            .ExecuteDeleteAsync();
    }

    private static string RequireApprovedConnection()
    {
        var connectionString = Environment.GetEnvironmentVariable("SCRIPE_API_TEST_POSTGRESQL");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("Set SCRIPE_API_TEST_POSTGRESQL to the approved disposable PostgreSQL scratch database.");
        }

        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        var isLoopback = string.Equals(builder.Host, "localhost", StringComparison.OrdinalIgnoreCase) ||
                         (IPAddress.TryParse(builder.Host, out var address) && IPAddress.IsLoopback(address));
        if (!isLoopback ||
            !builder.Database.StartsWith("SCRIPE_SHARED_SF_API_", StringComparison.Ordinal) ||
            !builder.Database.EndsWith("_TEST", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Finance acceptance requires an approved loopback SCRIPE_SHARED_SF_API_*_TEST database.");
        }

        return connectionString;
    }

    private sealed class BothSavesBarrier(int expectedArrivals) : SaveChangesInterceptor
    {
        private readonly TaskCompletionSource _bothArrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _arrivals;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (Interlocked.Increment(ref _arrivals) == expectedArrivals)
            {
                _bothArrived.TrySetResult();
            }

            await _bothArrived.Task.WaitAsync(cancellationToken);
            return result;
        }
    }

    private sealed class TestIdEncryptionService : IIdEncryptionService
    {
        public string Encrypt(Guid id) => id.ToString("D");
        public Guid Decrypt(string encryptedId) => Guid.Parse(encryptedId);
        public Guid? TryDecrypt(string encryptedId) => Guid.TryParse(encryptedId, out var id) ? id : null;
        public string EncryptInt(int id) => id.ToString(System.Globalization.CultureInfo.InvariantCulture);
        public int DecryptInt(string encryptedId) => int.Parse(encryptedId, System.Globalization.CultureInfo.InvariantCulture);
        public string EncryptString(string plainText) => plainText;
        public string DecryptString(string encryptedText) => encryptedText;
    }
}

public sealed class PostgreSqlScratchFactAttribute : FactAttribute
{
    public PostgreSqlScratchFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("SCRIPE_API_TEST_POSTGRESQL")))
        {
            Skip = "Requires the explicitly configured disposable PostgreSQL scratch database.";
        }
    }
}

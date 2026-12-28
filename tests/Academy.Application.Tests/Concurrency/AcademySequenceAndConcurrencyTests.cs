using System.Collections.Concurrent;
using System.Data.Common;
using System.Net;
using Academy.Application.Abstractions;
using Academy.Application.Commands;
using Academy.Application.DTOs;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using Academy.Infrastructure.Persistence;
using Academy.Infrastructure.Services;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.DTOs;
using Core.Application.Idempotency;
using Core.Application.Localization;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.Database;
using Core.Infrastructure.Hubs;
using Core.Infrastructure.Idempotency;
using Core.Infrastructure.Persistence;
using Core.Infrastructure.Services;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using NSubstitute;
using Oracle.EntityFrameworkCore.Infrastructure;
using TestCommon.Authorization;
using TestCommon.Persistence;

namespace Academy.Application.Tests.Concurrency;

/// <summary>
/// Live database durability, sequence allocation, optimistic concurrency, 3-TX idempotency,
/// receipt purge, and idempotent notification verification across unit and live disposable
/// PostgreSQL / SQL Server / Oracle databases.
/// </summary>
public sealed class AcademySequenceAndConcurrencyTests
{
    public const string PostgreSqlConnectionVar = "SCRIPE_ACADEMY_S5_POSTGRES_TEST_CONNECTION";
    public const string SqlServerConnectionVar = "SCRIPE_QA_SQLSERVER_CONNECTION";
    public const string OracleConnectionVar = "SCRIPE_QA_ORACLE_CONNECTION";

    [Fact]
    public async Task UpdateSeasonCommandHandler_AdvancesRowVersion_AndRejectsStaleExpectedVersionWithConflict()
    {
        var dbName = $"academy-season-concurrency-{Guid.NewGuid():N}";
        var tenantId = Guid.NewGuid();
        var currentUser = FakeCurrentUser.Authenticated().ForTenant(tenantId);
        var localizer = Substitute.For<ILocalizer>();

        var options = new DbContextOptionsBuilder<PostgreSqlAcademyDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;

        await using var createDb = new PostgreSqlAcademyDbContext(
            options,
            new DatabaseOptions { Provider = "PostgreSql", Schema = "academy" },
            currentUser
        );
        var createHandler = new CreateSeasonCommandHandler(
            new AcademyRepository<AcademySeason>(createDb),
            new AcademyUnitOfWork(createDb),
            currentUser,
            localizer
        );

        var created = await createHandler.Handle(
            new CreateSeasonCommand(
                "Autumn Term",
                "فصل الخريف",
                new DateOnly(2026, 9, 1),
                new DateOnly(2026, 12, 20)
            ),
            CancellationToken.None
        );

        created.IsSuccess.Should().BeTrue();
        var initialVersion = created.Value.RowVersion;
        initialVersion.Should().NotBeNullOrEmpty();

        await using var updateDb = new PostgreSqlAcademyDbContext(
            options,
            new DatabaseOptions { Provider = "PostgreSql", Schema = "academy" },
            currentUser
        );
        var updateHandler = new UpdateSeasonCommandHandler(
            new AcademyRepository<AcademySeason>(updateDb),
            new AcademyUnitOfWork(updateDb),
            currentUser,
            localizer
        );

        var updated = await updateHandler.Handle(
            new UpdateSeasonCommand(
                created.Value.Id,
                "Autumn Term Updated",
                "فصل الخريف المحدث",
                new DateOnly(2026, 9, 1),
                new DateOnly(2026, 12, 22),
                SeasonStatus.Active,
                ExpectedVersion: initialVersion
            ),
            CancellationToken.None
        );

        updated.IsSuccess.Should().BeTrue();
        updated.Value.RowVersion.Should().NotBeNullOrEmpty();
        updated.Value.RowVersion.Should().NotBe(initialVersion);

        await using var staleDb = new PostgreSqlAcademyDbContext(
            options,
            new DatabaseOptions { Provider = "PostgreSql", Schema = "academy" },
            currentUser
        );
        var staleHandler = new UpdateSeasonCommandHandler(
            new AcademyRepository<AcademySeason>(staleDb),
            new AcademyUnitOfWork(staleDb),
            currentUser,
            localizer
        );

        var staleAttempt = await staleHandler.Handle(
            new UpdateSeasonCommand(
                created.Value.Id,
                "Stale Overwrite",
                "تعديل متضارب",
                new DateOnly(2026, 9, 1),
                new DateOnly(2026, 12, 25),
                SeasonStatus.Closed,
                ExpectedVersion: initialVersion
            ),
            CancellationToken.None
        );

        staleAttempt.IsFailure.Should().BeTrue();
        staleAttempt.Error.Type.Should().Be(ErrorType.Conflict);
        staleAttempt.Error.Code.Should().Be("ConcurrencyConflict");

        await using var verifyDb = new PostgreSqlAcademyDbContext(
            options,
            new DatabaseOptions { Provider = "PostgreSql", Schema = "academy" },
            currentUser
        );
        var persisted = await verifyDb.Seasons.SingleAsync(s => s.Id == created.Value.Id);
        persisted.NameEn.Should().Be("Autumn Term Updated");
        persisted.Status.Should().Be(SeasonStatus.Active);
    }

    [Fact]
    public async Task IdempotencyBehavior_WithRealAcademyCommands_EnforcesReplay_PayloadMismatch_AndRotateQrNonReplayableSecret()
    {
        var dbName = $"academy-idemp-unit-{Guid.NewGuid():N}";
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var currentUser = FakeCurrentUser.Authenticated().WithId(userId).ForTenant(tenantId);

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMemoryCache();
        services.AddSingleton<ICacheService, MemoryCacheService>();
        services.AddSingleton<IIdEncryptionService>(_ => CreateTestIdEncryptionService());
        services.AddScoped<ICurrentUser>(_ => currentUser);
        services.AddScoped<IIdempotencyContext, IdempotencyContext>();
        services.AddScoped(_ => new PostgreSqlAcademyDbContext(
            new DbContextOptionsBuilder<PostgreSqlAcademyDbContext>()
                .UseInMemoryDatabase(dbName)
                .Options,
            new DatabaseOptions { Provider = "PostgreSql", Schema = "academy" },
            currentUser
        ));
        services.AddScoped<AcademyDbContext>(sp =>
            sp.GetRequiredService<PostgreSqlAcademyDbContext>()
        );
        services.AddModuleReceiptContext<AcademyDbContext>("Academy");

        await using var provider = services.BuildServiceProvider();

        // 1. CreateSeasonCommand replay & payload mismatch (409)
        var seasonKey = $"season-key-{Guid.NewGuid():N}";
        var cmd1 = new CreateSeasonCommand(
            "Spring",
            "الربيع",
            new DateOnly(2027, 2, 1),
            new DateOnly(2027, 5, 15)
        )
        {
            IdempotencyKey = seasonKey,
        };
        var seasonDto = new SeasonDto(
            Guid.NewGuid(),
            cmd1.NameEn,
            cmd1.NameAr,
            cmd1.StartDate,
            cmd1.EndDate,
            SeasonStatus.Draft.ToString(),
            Convert.ToBase64String(Guid.NewGuid().ToByteArray())
        );
        var createCalls = 0;

        using (var scope1 = provider.CreateScope())
        {
            var behavior = new IdempotencyBehavior<CreateSeasonCommand, Result<SeasonDto>>(
                scope1.ServiceProvider,
                NullLogger<IdempotencyBehavior<CreateSeasonCommand, Result<SeasonDto>>>.Instance
            );
            var ctx = scope1.ServiceProvider.GetRequiredService<IIdempotencyContext>();
            var first = await behavior.Handle(
                cmd1,
                () =>
                {
                    createCalls++;
                    return Task.FromResult(Result<SeasonDto>.Success(seasonDto));
                },
                CancellationToken.None
            );

            first.IsSuccess.Should().BeTrue();
            first.IsReplay().Should().BeFalse();
            ctx.IsReplay.Should().BeFalse();
        }

        // Clear L1 cache to prove L2 durable receipt replay works across cache miss
        using (var flushScope = provider.CreateScope())
        {
            ((MemoryCache)flushScope.ServiceProvider.GetRequiredService<IMemoryCache>()).Compact(
                1.0
            );
        }

        using (var scope2 = provider.CreateScope())
        {
            var behavior = new IdempotencyBehavior<CreateSeasonCommand, Result<SeasonDto>>(
                scope2.ServiceProvider,
                NullLogger<IdempotencyBehavior<CreateSeasonCommand, Result<SeasonDto>>>.Instance
            );
            var ctx = scope2.ServiceProvider.GetRequiredService<IIdempotencyContext>();
            var replay = await behavior.Handle(
                cmd1,
                () =>
                {
                    createCalls++;
                    return Task.FromResult(Result<SeasonDto>.Success(seasonDto));
                },
                CancellationToken.None
            );

            replay.IsSuccess.Should().BeTrue();
            replay.IsReplay().Should().BeTrue();
            ctx.IsReplay.Should().BeTrue();
            replay.Value.Id.Should().Be(seasonDto.Id);
            createCalls.Should().Be(1);
        }

        using (var scope3 = provider.CreateScope())
        {
            var behavior = new IdempotencyBehavior<CreateSeasonCommand, Result<SeasonDto>>(
                scope3.ServiceProvider,
                NullLogger<IdempotencyBehavior<CreateSeasonCommand, Result<SeasonDto>>>.Instance
            );
            var mismatchedCmd = cmd1 with { NameEn = "Spring Modified" };
            var conflict = await behavior.Handle(
                mismatchedCmd,
                () =>
                {
                    createCalls++;
                    return Task.FromResult(Result<SeasonDto>.Success(seasonDto));
                },
                CancellationToken.None
            );

            conflict.IsFailure.Should().BeTrue();
            conflict.Error.Type.Should().Be(ErrorType.Conflict);
            conflict.Error.Code.Should().Be("idempotency.payload_mismatch");
            createCalls.Should().Be(1);
        }

        // 2. RotateAthleteQrCommand (IContainsSecretsInResponse) -> 409 idempotency.non_replayable_secret on replay
        var qrKey = $"rotate-qr-{Guid.NewGuid():N}";
        var rotateCmd = new RotateAthleteQrCommand(Guid.NewGuid()) { IdempotencyKey = qrKey };
        var qrDto = new AthleteQrDto(
            "ATH-00001",
            "secret-qr-token-32bytes",
            "/academy/card/secret-qr-token-32bytes",
            "data:image/png;base64,AAAA"
        );
        var rotateCalls = 0;

        using (var qrScope1 = provider.CreateScope())
        {
            var behavior = new IdempotencyBehavior<RotateAthleteQrCommand, Result<AthleteQrDto>>(
                qrScope1.ServiceProvider,
                NullLogger<
                    IdempotencyBehavior<RotateAthleteQrCommand, Result<AthleteQrDto>>
                >.Instance
            );
            var first = await behavior.Handle(
                rotateCmd,
                () =>
                {
                    rotateCalls++;
                    return Task.FromResult(Result<AthleteQrDto>.Success(qrDto));
                },
                CancellationToken.None
            );

            first.IsSuccess.Should().BeTrue();
        }

        using (var qrScope2 = provider.CreateScope())
        {
            var behavior = new IdempotencyBehavior<RotateAthleteQrCommand, Result<AthleteQrDto>>(
                qrScope2.ServiceProvider,
                NullLogger<
                    IdempotencyBehavior<RotateAthleteQrCommand, Result<AthleteQrDto>>
                >.Instance
            );
            var replayAttempt = await behavior.Handle(
                rotateCmd,
                () =>
                {
                    rotateCalls++;
                    return Task.FromResult(Result<AthleteQrDto>.Success(qrDto));
                },
                CancellationToken.None
            );

            replayAttempt.IsFailure.Should().BeTrue();
            replayAttempt.Error.Type.Should().Be(ErrorType.Conflict);
            replayAttempt.Error.Code.Should().Be("idempotency.non_replayable_secret");
            rotateCalls.Should().Be(1);
        }
    }

    [DisposablePostgreSqlFact]
    public async Task SequenceGenerator_PostgreSql_Concurrent24Callers_EnsureFloor_CacheFlushRestart_AndYearlyRollover()
    {
        var connStr = GetApprovedPostgreSqlConnectionString();
        var tenantConcurrent = Guid.NewGuid();
        var tenantFloor = Guid.NewGuid();
        var tenantRollover = Guid.NewGuid();

        try
        {
            // 1. 24 parallel concurrent allocations behind a start barrier -> strictly ATH-00001..ATH-00024
            await using (var provider1 = BuildPostgreSqlCoreProvider(connStr))
            {
                var gate = new TaskCompletionSource(
                    TaskCreationOptions.RunContinuationsAsynchronously
                );
                var tasks = Enumerable
                    .Range(0, 24)
                    .Select(async _ =>
                    {
                        await gate.Task;
                        using var scope = provider1.CreateScope();
                        var numberGen =
                            scope.ServiceProvider.GetRequiredService<IAthleteNumberGenerator>();
                        return await numberGen.NextAthleteNumberAsync(tenantConcurrent);
                    })
                    .ToArray();

                gate.SetResult();
                var generated = await Task.WhenAll(tasks);

                generated.Should().HaveCount(24);
                generated.Distinct(StringComparer.Ordinal).Should().HaveCount(24);
                var expected = Enumerable.Range(1, 24).Select(i => $"ATH-{i:D5}").ToArray();
                generated
                    .OrderBy(static x => x, StringComparer.Ordinal)
                    .Should()
                    .BeEquivalentTo(expected);

                // Flush ICacheService / IMemoryCache while provider1 is alive
                var cache = provider1.GetRequiredService<ICacheService>();
                await cache.RemoveByPrefixAsync("seq-");
                ((MemoryCache)provider1.GetRequiredService<IMemoryCache>()).Compact(1.0);
            }

            // 2. Simulated app restart (brand-new ServiceProvider + empty cache) continues at ATH-00025
            await using (var provider2 = BuildPostgreSqlCoreProvider(connStr))
            {
                var numberGen2 = provider2.GetRequiredService<IAthleteNumberGenerator>();
                var afterRestart = await numberGen2.NextAthleteNumberAsync(tenantConcurrent);
                afterRestart.Should().Be("ATH-00025");

                // 3. EnsureFloorAsync (Baseline B LastNumber=3 -> ATH-00004) + monotonic non-regression
                var seqGen = provider2.GetRequiredService<ISequenceGenerator>();
                await seqGen.EnsureFloorAsync(
                    tenantFloor,
                    AthleteNumberGenerator.SequenceKey,
                    3,
                    SequenceResetPeriod.None
                );
                (await numberGen2.NextAthleteNumberAsync(tenantFloor)).Should().Be("ATH-00004");

                await seqGen.EnsureFloorAsync(
                    tenantFloor,
                    AthleteNumberGenerator.SequenceKey,
                    2,
                    SequenceResetPeriod.None
                );
                (await numberGen2.NextAthleteNumberAsync(tenantFloor)).Should().Be("ATH-00005");

                // 4. ResetPeriod.Yearly Jan-1 rollover vs ResetPeriod.None continuity
                var nowUtc = DateTime.UtcNow;
                var priorYearKey = (nowUtc.Year - 1).ToString(
                    System.Globalization.CultureInfo.InvariantCulture
                );

                using (var seedScope = provider2.CreateScope())
                {
                    var db = seedScope.ServiceProvider.GetRequiredService<CoreDbContext>();
                    db.CoreSequenceCounters.AddRange(
                        new CoreSequenceCounter
                        {
                            Id = Guid.NewGuid(),
                            TenantId = tenantRollover,
                            SequenceKey = "QA-YEARLY",
                            PeriodKey = priorYearKey,
                            LastNumber = 77,
                            UpdatedAtUtc = nowUtc.AddDays(-366),
                        },
                        new CoreSequenceCounter
                        {
                            Id = Guid.NewGuid(),
                            TenantId = tenantRollover,
                            SequenceKey = "QA-NONE",
                            PeriodKey = "ALL",
                            LastNumber = 50,
                            UpdatedAtUtc = nowUtc.AddDays(-366),
                        }
                    );
                    await db.SaveChangesAsync();
                }

                var yearlyVal = await seqGen.NextAsync(
                    tenantRollover,
                    "QA-YEARLY",
                    "YR-{YYYY}-{0000}",
                    SequenceResetPeriod.Yearly
                );
                yearlyVal.Should().Be($"YR-{nowUtc:yyyy}-0001");

                var noneVal = await seqGen.NextAsync(
                    tenantRollover,
                    "QA-NONE",
                    "NO-{0000}",
                    SequenceResetPeriod.None
                );
                noneVal.Should().Be("NO-0051");

                using var verifyScope = provider2.CreateScope();
                var verifyDb = verifyScope.ServiceProvider.GetRequiredService<CoreDbContext>();
                var priorRow = await verifyDb
                    .CoreSequenceCounters.AsNoTracking()
                    .SingleAsync(c =>
                        c.TenantId == tenantRollover
                        && c.SequenceKey == "QA-YEARLY"
                        && c.PeriodKey == priorYearKey
                    );
                priorRow.LastNumber.Should().Be(77);
            }
        }
        finally
        {
            await using var cleanupProvider = BuildPostgreSqlCoreProvider(connStr);
            using var cleanupScope = cleanupProvider.CreateScope();
            var db = cleanupScope.ServiceProvider.GetRequiredService<CoreDbContext>();
            await db
                .CoreSequenceCounters.Where(c =>
                    c.TenantId == tenantConcurrent
                    || c.TenantId == tenantFloor
                    || c.TenantId == tenantRollover
                )
                .ExecuteDeleteAsync();
        }
    }

    [DisposablePostgreSqlFact]
    public async Task Idempotency_3TxProtocol_PostgreSql_Replay_Mismatch_ConcurrentRace_RotateQr_SeasonRowVersion_AndPurgeJob()
    {
        var connStr = GetApprovedPostgreSqlConnectionString();
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var currentUser = FakeCurrentUser.Authenticated().WithId(userId).ForTenant(tenantId);
        var localizer = Substitute.For<ILocalizer>();
        var createdSeasonIds = new List<Guid>();
        var coreReceiptKeyPrefix = $"qa-core-purge-{Guid.NewGuid():N}";
        var acadReceiptKeyPrefix = $"qa-acad-purge-{Guid.NewGuid():N}";

        await using var provider = BuildPostgreSqlAcademyAndCoreProvider(connStr, currentUser);

        try
        {
            // 1. Real 3-TX protocol on CreateSeasonCommand -> DB Season + encrypted receipt + L2 replay + 409 mismatch
            var idemKey = $"pg-season-{Guid.NewGuid():N}";
            var cmd = new CreateSeasonCommand(
                "Live PG Season",
                "موسم تجريبي",
                new DateOnly(2027, 1, 10),
                new DateOnly(2027, 4, 30)
            )
            {
                IdempotencyKey = idemKey,
            };

            SeasonDto firstSeason;
            using (var scope1 = provider.CreateScope())
            {
                var db = scope1.ServiceProvider.GetRequiredService<AcademyDbContext>();
                var handler = new CreateSeasonCommandHandler(
                    new AcademyRepository<AcademySeason>(db),
                    new AcademyUnitOfWork(db),
                    currentUser,
                    localizer
                );
                var behavior = new IdempotencyBehavior<CreateSeasonCommand, Result<SeasonDto>>(
                    scope1.ServiceProvider,
                    NullLogger<IdempotencyBehavior<CreateSeasonCommand, Result<SeasonDto>>>.Instance
                );

                var res1 = await behavior.Handle(
                    cmd,
                    () => handler.Handle(cmd, CancellationToken.None),
                    CancellationToken.None
                );
                res1.IsSuccess.Should().BeTrue();
                res1.IsReplay().Should().BeFalse();
                firstSeason = res1.Value;
                createdSeasonIds.Add(firstSeason.Id);
            }

            // Flush L1 cache -> force L2 durable PostgreSQL academy.idempotency_receipts replay
            ((MemoryCache)provider.GetRequiredService<IMemoryCache>()).Compact(1.0);

            using (var scope2 = provider.CreateScope())
            {
                var db = scope2.ServiceProvider.GetRequiredService<AcademyDbContext>();
                var ctx = scope2.ServiceProvider.GetRequiredService<IIdempotencyContext>();
                var handler = new CreateSeasonCommandHandler(
                    new AcademyRepository<AcademySeason>(db),
                    new AcademyUnitOfWork(db),
                    currentUser,
                    localizer
                );
                var behavior = new IdempotencyBehavior<CreateSeasonCommand, Result<SeasonDto>>(
                    scope2.ServiceProvider,
                    NullLogger<IdempotencyBehavior<CreateSeasonCommand, Result<SeasonDto>>>.Instance
                );

                var replay = await behavior.Handle(
                    cmd,
                    () => handler.Handle(cmd, CancellationToken.None),
                    CancellationToken.None
                );
                replay.IsSuccess.Should().BeTrue();
                replay.IsReplay().Should().BeTrue();
                ctx.IsReplay.Should().BeTrue();
                replay.Value.Id.Should().Be(firstSeason.Id);

                var seasonCount = await db.Seasons.CountAsync(s =>
                    s.TenantId == tenantId && !s.IsDeleted
                );
                seasonCount.Should().Be(1);
            }

            // Same key + different payload -> 409 idempotency.payload_mismatch
            using (var scope3 = provider.CreateScope())
            {
                var db = scope3.ServiceProvider.GetRequiredService<AcademyDbContext>();
                var handler = new CreateSeasonCommandHandler(
                    new AcademyRepository<AcademySeason>(db),
                    new AcademyUnitOfWork(db),
                    currentUser,
                    localizer
                );
                var behavior = new IdempotencyBehavior<CreateSeasonCommand, Result<SeasonDto>>(
                    scope3.ServiceProvider,
                    NullLogger<IdempotencyBehavior<CreateSeasonCommand, Result<SeasonDto>>>.Instance
                );

                var mismatchCmd = cmd with { NameEn = "Live PG Season Tampered" };
                var mismatch = await behavior.Handle(
                    mismatchCmd,
                    () => handler.Handle(mismatchCmd, CancellationToken.None),
                    CancellationToken.None
                );
                mismatch.IsFailure.Should().BeTrue();
                mismatch.Error.Type.Should().Be(ErrorType.Conflict);
                mismatch.Error.Code.Should().Be("idempotency.payload_mismatch");
            }

            // 2. Live PG AcademySeason.RowVersion optimistic concurrency check
            using (var rowVerScope = provider.CreateScope())
            {
                var db = rowVerScope.ServiceProvider.GetRequiredService<AcademyDbContext>();
                var updateHandler = new UpdateSeasonCommandHandler(
                    new AcademyRepository<AcademySeason>(db),
                    new AcademyUnitOfWork(db),
                    currentUser,
                    localizer
                );

                var staleRes = await updateHandler.Handle(
                    new UpdateSeasonCommand(
                        firstSeason.Id,
                        "Stale PG Update",
                        "تعديل قديم",
                        firstSeason.StartDate,
                        firstSeason.EndDate,
                        SeasonStatus.Active,
                        ExpectedVersion: Convert.ToBase64String(Guid.NewGuid().ToByteArray())
                    ),
                    CancellationToken.None
                );
                staleRes.IsFailure.Should().BeTrue();
                staleRes.Error.Type.Should().Be(ErrorType.Conflict);

                var validRes = await updateHandler.Handle(
                    new UpdateSeasonCommand(
                        firstSeason.Id,
                        "Live PG Season Active",
                        "موسم تجريبي نشط",
                        firstSeason.StartDate,
                        firstSeason.EndDate,
                        SeasonStatus.Active,
                        ExpectedVersion: firstSeason.RowVersion
                    ),
                    CancellationToken.None
                );
                validRes.IsSuccess.Should().BeTrue();
                validRes.Value.RowVersion.Should().NotBe(firstSeason.RowVersion);
            }

            // 3. Concurrent unique receipt race (TX1 InProgress claim blocks concurrent caller with 409 idempotency.in_progress)
            var raceKey = $"pg-race-{Guid.NewGuid():N}";
            var raceCmd = new CreateSeasonCommand(
                "Concurrent Season",
                "موسم متزامن",
                new DateOnly(2027, 6, 1),
                new DateOnly(2027, 8, 30)
            )
            {
                IdempotencyKey = raceKey,
            };

            var tx1EnteredHandler = new TaskCompletionSource(
                TaskCreationOptions.RunContinuationsAsynchronously
            );
            var releaseTx1Handler = new TaskCompletionSource(
                TaskCreationOptions.RunContinuationsAsynchronously
            );
            var handlerCalls = 0;

            var winnerTask = Task.Run(async () =>
            {
                using var scope = provider.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AcademyDbContext>();
                var handler = new CreateSeasonCommandHandler(
                    new AcademyRepository<AcademySeason>(db),
                    new AcademyUnitOfWork(db),
                    currentUser,
                    localizer
                );
                var behavior = new IdempotencyBehavior<CreateSeasonCommand, Result<SeasonDto>>(
                    scope.ServiceProvider,
                    NullLogger<IdempotencyBehavior<CreateSeasonCommand, Result<SeasonDto>>>.Instance
                );

                return await behavior.Handle(
                    raceCmd,
                    async () =>
                    {
                        Interlocked.Increment(ref handlerCalls);
                        tx1EnteredHandler.TrySetResult();
                        await releaseTx1Handler.Task;
                        return await handler.Handle(raceCmd, CancellationToken.None);
                    },
                    CancellationToken.None
                );
            });

            await tx1EnteredHandler.Task.WaitAsync(TimeSpan.FromSeconds(10));

            Result<SeasonDto> racerResult;
            using (var racerScope = provider.CreateScope())
            {
                var racerBehavior = new IdempotencyBehavior<CreateSeasonCommand, Result<SeasonDto>>(
                    racerScope.ServiceProvider,
                    NullLogger<IdempotencyBehavior<CreateSeasonCommand, Result<SeasonDto>>>.Instance
                );
                racerResult = await racerBehavior.Handle(
                    raceCmd,
                    () =>
                    {
                        Interlocked.Increment(ref handlerCalls);
                        return Task.FromResult(
                            Result.Failure<SeasonDto>(
                                Error.Problem("Should not execute concurrently")
                            )
                        );
                    },
                    CancellationToken.None
                );
            }

            releaseTx1Handler.SetResult();
            var winnerResult = await winnerTask;

            winnerResult.IsSuccess.Should().BeTrue();
            createdSeasonIds.Add(winnerResult.Value.Id);
            racerResult.IsFailure.Should().BeTrue();
            racerResult.Error.Type.Should().Be(ErrorType.Conflict);
            racerResult.Error.Code.Should().Be("idempotency.in_progress");
            handlerCalls.Should().Be(1);

            // Prove DB unique index IX_idemp_rcpt_ten_act_op_key rejects raw duplicate inserts at PostgreSQL level
            using (var dupScopeA = provider.CreateScope())
            using (var dupScopeB = provider.CreateScope())
            {
                var dbA = dupScopeA.ServiceProvider.GetRequiredService<AcademyDbContext>();
                var dbB = dupScopeB.ServiceProvider.GetRequiredService<AcademyDbContext>();
                var dupKeyHash = IdempotencyReceiptHelper.ComputeKeyHash(
                    $"raw-dup-{Guid.NewGuid():N}"
                );

                var rowA = CreateTestReceipt(
                    tenantId,
                    "actor-dup",
                    "OpDup",
                    dupKeyHash,
                    DateTime.UtcNow.AddDays(10)
                );
                var rowB = CreateTestReceipt(
                    tenantId,
                    "actor-dup",
                    "OpDup",
                    dupKeyHash,
                    DateTime.UtcNow.AddDays(10)
                );

                dbA.IdempotencyReceipts.Add(rowA);
                await dbA.SaveChangesAsync();

                dbB.IdempotencyReceipts.Add(rowB);
                var dupEx = await Assert.ThrowsAsync<DbUpdateException>(() =>
                    dbB.SaveChangesAsync()
                );
                dupEx.InnerException.Should().NotBeNull();
            }

            // 4. RotateAthleteQrCommand on live PG receipt store -> 409 idempotency.non_replayable_secret on replay
            var rotateKey = $"pg-rotate-{Guid.NewGuid():N}";
            var rotateCmd = new RotateAthleteQrCommand(Guid.NewGuid())
            {
                IdempotencyKey = rotateKey,
            };
            var qrPayload = new AthleteQrDto(
                "ATH-00099",
                "secret-tok",
                "/academy/card/secret-tok",
                "data:image/png;base64,AAAA"
            );
            using (var qrScope1 = provider.CreateScope())
            {
                var behavior = new IdempotencyBehavior<
                    RotateAthleteQrCommand,
                    Result<AthleteQrDto>
                >(
                    qrScope1.ServiceProvider,
                    NullLogger<
                        IdempotencyBehavior<RotateAthleteQrCommand, Result<AthleteQrDto>>
                    >.Instance
                );
                var res = await behavior.Handle(
                    rotateCmd,
                    () => Task.FromResult(Result<AthleteQrDto>.Success(qrPayload)),
                    CancellationToken.None
                );
                res.IsSuccess.Should().BeTrue();
            }
            using (var qrScope2 = provider.CreateScope())
            {
                var behavior = new IdempotencyBehavior<
                    RotateAthleteQrCommand,
                    Result<AthleteQrDto>
                >(
                    qrScope2.ServiceProvider,
                    NullLogger<
                        IdempotencyBehavior<RotateAthleteQrCommand, Result<AthleteQrDto>>
                    >.Instance
                );
                var res2 = await behavior.Handle(
                    rotateCmd,
                    () => Task.FromResult(Result<AthleteQrDto>.Success(qrPayload)),
                    CancellationToken.None
                );
                res2.IsFailure.Should().BeTrue();
                res2.Error.Type.Should().Be(ErrorType.Conflict);
                res2.Error.Code.Should().Be("idempotency.non_replayable_secret");
            }

            // 5. IdempotencyReceiptPurgeJob against live PostgreSQL ExecuteDeleteAsync across Core + Academy
            var expiredCoreKey = $"{coreReceiptKeyPrefix}-expired";
            var activeCoreKey = $"{coreReceiptKeyPrefix}-active";
            var expiredAcadKey = $"{acadReceiptKeyPrefix}-expired";
            var activeAcadKey = $"{acadReceiptKeyPrefix}-active";

            using (var seedPurgeScope = provider.CreateScope())
            {
                var coreDb = seedPurgeScope.ServiceProvider.GetRequiredService<CoreDbContext>();
                var acadDb = seedPurgeScope.ServiceProvider.GetRequiredService<AcademyDbContext>();
                var now = DateTime.UtcNow;

                coreDb.IdempotencyReceipts.AddRange(
                    CreateTestReceipt(
                        tenantId,
                        "actor-purge",
                        "OpPurge",
                        expiredCoreKey,
                        now.AddDays(-45)
                    ),
                    CreateTestReceipt(
                        tenantId,
                        "actor-purge",
                        "OpPurge",
                        activeCoreKey,
                        now.AddDays(10)
                    )
                );
                acadDb.IdempotencyReceipts.AddRange(
                    CreateTestReceipt(
                        tenantId,
                        "actor-purge",
                        "OpPurge",
                        expiredAcadKey,
                        now.AddDays(-45)
                    ),
                    CreateTestReceipt(
                        tenantId,
                        "actor-purge",
                        "OpPurge",
                        activeAcadKey,
                        now.AddDays(10)
                    )
                );

                await coreDb.SaveChangesAsync();
                await acadDb.SaveChangesAsync();
            }

            var purgeJob = new IdempotencyReceiptPurgeJob(
                provider.GetRequiredService<IServiceScopeFactory>(),
                NullLogger<IdempotencyReceiptPurgeJob>.Instance,
                Microsoft.Extensions.Options.Options.Create(
                    new IdempotencyOptions { DurableRetentionDays = 30 }
                )
            );
            await purgeJob.ExecuteAsync(CancellationToken.None);

            using (var verifyPurgeScope = provider.CreateScope())
            {
                var coreDb = verifyPurgeScope.ServiceProvider.GetRequiredService<CoreDbContext>();
                var acadDb =
                    verifyPurgeScope.ServiceProvider.GetRequiredService<AcademyDbContext>();

                var remainingCore = await coreDb
                    .IdempotencyReceipts.IgnoreQueryFilters()
                    .Where(r => r.TenantId == tenantId && r.Operation == "OpPurge")
                    .Select(r => r.KeyHash)
                    .ToListAsync();
                var remainingAcad = await acadDb
                    .IdempotencyReceipts.IgnoreQueryFilters()
                    .Where(r => r.TenantId == tenantId && r.Operation == "OpPurge")
                    .Select(r => r.KeyHash)
                    .ToListAsync();

                remainingCore.Should().BeEquivalentTo([activeCoreKey]);
                remainingAcad.Should().BeEquivalentTo([activeAcadKey]);
            }
        }
        finally
        {
            using var cleanScope = provider.CreateScope();
            var coreDb = cleanScope.ServiceProvider.GetRequiredService<CoreDbContext>();
            var acadDb = cleanScope.ServiceProvider.GetRequiredService<AcademyDbContext>();

            await coreDb
                .IdempotencyReceipts.IgnoreQueryFilters()
                .Where(r => r.TenantId == tenantId)
                .ExecuteDeleteAsync();
            await acadDb
                .IdempotencyReceipts.IgnoreQueryFilters()
                .Where(r => r.TenantId == tenantId)
                .ExecuteDeleteAsync();
            if (createdSeasonIds.Count > 0)
            {
                await acadDb
                    .Seasons.IgnoreQueryFilters()
                    .Where(s => createdSeasonIds.Contains(s.Id))
                    .ExecuteDeleteAsync();
            }
        }
    }

    [DisposablePostgreSqlFact]
    public async Task NotificationService_PostgreSql_MultiWorkerConcurrentDedup_AndFailedEmailRetry()
    {
        var connStr = GetApprovedPostgreSqlConnectionString();
        var tenantId = Guid.NewGuid();
        var raceUserId = Guid.NewGuid();
        var retryUserId = Guid.NewGuid();
        var validRecipients = new HashSet<Guid> { raceUserId, retryUserId };

        var clientProxy = Substitute.For<INotificationHubClient>();
        var emailAttempts = 0;
        var emailQueue = Substitute.For<IEmailQueue>();
        emailQueue
            .QueueEmailAsync(Arg.Any<EmailMessage>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                var attempt = Interlocked.Increment(ref emailAttempts);
                if (attempt == 1)
                {
                    return ValueTask.FromException(
                        new InvalidOperationException("Simulated SMTP transient failure")
                    );
                }

                return ValueTask.CompletedTask;
            });

        await using var provider = BuildNotificationPostgreSqlProvider(
            connStr,
            tenantId,
            validRecipients,
            clientProxy,
            emailQueue
        );

        var raceKey = $"qa-pg-notif-race-{Guid.NewGuid():N}";
        var retryKey = $"qa-pg-notif-retry-{Guid.NewGuid():N}";

        try
        {
            // 1. 12 concurrent workers racing on identical (ScopeTenantId, DispatchKey, TargetUserId) in live PostgreSQL
            var barrier = new TaskCompletionSource(
                TaskCreationOptions.RunContinuationsAsynchronously
            );
            var raceTasks = Enumerable
                .Range(0, 12)
                .Select(async _ =>
                {
                    await barrier.Task;
                    using var scope = provider.CreateScope();
                    var svc = scope.ServiceProvider.GetRequiredService<INotificationService>();
                    await svc.SendAsync(
                        title: "Session Reminder",
                        body: "Starts in 15 minutes",
                        type: NotificationType.Info,
                        target: NotificationTarget.User,
                        userId: raceUserId,
                        tenantId: tenantId,
                        category: NotificationCategory.Activity,
                        actionUrl: "/academy/sessions/enc-1",
                        metadataJson: null,
                        ct: CancellationToken.None,
                        idempotencyKey: raceKey,
                        titleEn: "Session Reminder",
                        titleAr: "تذكير بالجلسة",
                        bodyEn: "Starts in 15 minutes",
                        bodyAr: "تبدأ خلال 15 دقيقة"
                    );
                })
                .ToArray();

            barrier.SetResult();
            await Task.WhenAll(raceTasks);

            using (var verifyRaceScope = provider.CreateScope())
            {
                var db =
                    verifyRaceScope.ServiceProvider.GetRequiredService<NotificationPostgreSqlTestContext>();
                var dispatches = await db
                    .NotificationDispatchRecords.AsNoTracking()
                    .Where(d => d.ScopeTenantId == tenantId && d.DispatchKey == raceKey)
                    .ToListAsync();
                dispatches.Should().ContainSingle();
                dispatches[0].Status.Should().Be(NotificationDispatchStatus.Dispatched);
                dispatches[0].InAppDispatched.Should().BeTrue();

                var notifications = await db
                    .UserNotifications.AsNoTracking()
                    .Where(n => n.UserId == raceUserId)
                    .ToListAsync();
                notifications.Should().ContainSingle();
                notifications[0].TitleEn.Should().Be("Session Reminder");
                notifications[0].TitleAr.Should().Be("تذكير بالجلسة");
                notifications[0].BodyEn.Should().Be("Starts in 15 minutes");
                notifications[0].BodyAr.Should().Be("تبدأ خلال 15 دقيقة");
            }

            await clientProxy.Received(1).ReceiveNotification(Arg.Any<NotificationPushDto>());

            // 2. Failed-send retry: Attempt 1 fails email (NotificationCategory.Security forces email + in-app) -> Attempt 2 retries email without duplicating UserNotification
            using (var attempt1Scope = provider.CreateScope())
            {
                var svc = attempt1Scope.ServiceProvider.GetRequiredService<INotificationService>();
                await svc.SendAsync(
                    title: "Security Notice",
                    body: "Session safety update",
                    type: NotificationType.Warning,
                    target: NotificationTarget.User,
                    userId: retryUserId,
                    tenantId: tenantId,
                    category: NotificationCategory.Security,
                    actionUrl: "/academy/sessions/enc-2",
                    metadataJson: null,
                    ct: CancellationToken.None,
                    idempotencyKey: retryKey
                );
            }

            using (var midScope = provider.CreateScope())
            {
                var db =
                    midScope.ServiceProvider.GetRequiredService<NotificationPostgreSqlTestContext>();
                var failedRow = await db
                    .NotificationDispatchRecords.AsNoTracking()
                    .SingleAsync(d => d.ScopeTenantId == tenantId && d.DispatchKey == retryKey);
                failedRow.Status.Should().Be(NotificationDispatchStatus.Failed);
                failedRow.InAppDispatched.Should().BeTrue();
                failedRow.EmailDispatched.Should().BeFalse();
                failedRow.AttemptCount.Should().Be(1);
                failedRow.LastError.Should().Contain("Simulated SMTP transient failure");
            }

            using (var attempt2Scope = provider.CreateScope())
            {
                var svc = attempt2Scope.ServiceProvider.GetRequiredService<INotificationService>();
                await svc.SendAsync(
                    title: "Security Notice",
                    body: "Session safety update",
                    type: NotificationType.Warning,
                    target: NotificationTarget.User,
                    userId: retryUserId,
                    tenantId: tenantId,
                    category: NotificationCategory.Security,
                    actionUrl: "/academy/sessions/enc-2",
                    metadataJson: null,
                    ct: CancellationToken.None,
                    idempotencyKey: retryKey
                );
            }

            using (var verifyRetryScope = provider.CreateScope())
            {
                var db =
                    verifyRetryScope.ServiceProvider.GetRequiredService<NotificationPostgreSqlTestContext>();
                var retryNotifications = await db
                    .UserNotifications.AsNoTracking()
                    .Where(n => n.UserId == retryUserId)
                    .ToListAsync();
                retryNotifications.Should().ContainSingle();

                var finalDispatch = await db
                    .NotificationDispatchRecords.AsNoTracking()
                    .SingleAsync(d => d.ScopeTenantId == tenantId && d.DispatchKey == retryKey);
                finalDispatch.Status.Should().Be(NotificationDispatchStatus.Dispatched);
                finalDispatch.InAppDispatched.Should().BeTrue();
                finalDispatch.EmailDispatched.Should().BeTrue();
                finalDispatch.AttemptCount.Should().Be(2);
                finalDispatch.LastError.Should().BeNull();
            }

            // Total SignalR calls across raceUser (1) + retryUser (1) must equal 2 (never 3 on retry)
            await clientProxy.Received(2).ReceiveNotification(Arg.Any<NotificationPushDto>());
            await emailQueue
                .Received(2)
                .QueueEmailAsync(Arg.Any<EmailMessage>(), Arg.Any<CancellationToken>());
        }
        finally
        {
            using var cleanupScope = provider.CreateScope();
            var db =
                cleanupScope.ServiceProvider.GetRequiredService<NotificationPostgreSqlTestContext>();
            await db
                .NotificationDispatchRecords.Where(d => d.ScopeTenantId == tenantId)
                .ExecuteDeleteAsync();
            await db
                .UserNotifications.Where(n => n.UserId == raceUserId || n.UserId == retryUserId)
                .ExecuteDeleteAsync();
        }
    }

    [DisposableSqlServerFact]
    public async Task SequenceGenerator_SqlServer_EnsureFloor_AndConcurrent20Callers_ZeroCollisions()
    {
        var connStr = GetApprovedSqlServerConnectionString();
        var tenantId = Guid.NewGuid();

        await using var provider = BuildSqlServerCoreProvider(connStr);
        try
        {
            var seqGen = provider.GetRequiredService<ISequenceGenerator>();
            var athleteGen = provider.GetRequiredService<IAthleteNumberGenerator>();

            await seqGen.EnsureFloorAsync(
                tenantId,
                AthleteNumberGenerator.SequenceKey,
                3,
                SequenceResetPeriod.None
            );
            (await athleteGen.NextAthleteNumberAsync(tenantId)).Should().Be("ATH-00004");

            var barrier = new TaskCompletionSource(
                TaskCreationOptions.RunContinuationsAsynchronously
            );
            var tasks = Enumerable
                .Range(0, 20)
                .Select(async _ =>
                {
                    await barrier.Task;
                    using var scope = provider.CreateScope();
                    return await scope
                        .ServiceProvider.GetRequiredService<IAthleteNumberGenerator>()
                        .NextAthleteNumberAsync(tenantId);
                })
                .ToArray();

            barrier.SetResult();
            var generated = await Task.WhenAll(tasks);

            generated.Should().HaveCount(20);
            generated.Distinct(StringComparer.Ordinal).Should().HaveCount(20);
            var expected = Enumerable.Range(5, 20).Select(i => $"ATH-{i:D5}").ToArray();
            generated
                .OrderBy(static x => x, StringComparer.Ordinal)
                .Should()
                .BeEquivalentTo(expected);
        }
        finally
        {
            using var cleanupScope = provider.CreateScope();
            var db = cleanupScope.ServiceProvider.GetRequiredService<CoreDbContext>();
            await db.CoreSequenceCounters.Where(c => c.TenantId == tenantId).ExecuteDeleteAsync();
        }
    }

    [DisposableOracleFact]
    public async Task SequenceGenerator_Oracle_EnsureFloor_AndConcurrent20Callers_ZeroCollisions()
    {
        var connStr = GetApprovedOracleConnectionString();
        var tenantId = Guid.NewGuid();

        await using var provider = BuildOracleCoreProvider(connStr);
        try
        {
            var seqGen = provider.GetRequiredService<ISequenceGenerator>();
            var athleteGen = provider.GetRequiredService<IAthleteNumberGenerator>();

            await seqGen.EnsureFloorAsync(
                tenantId,
                AthleteNumberGenerator.SequenceKey,
                3,
                SequenceResetPeriod.None
            );
            (await athleteGen.NextAthleteNumberAsync(tenantId)).Should().Be("ATH-00004");

            var barrier = new TaskCompletionSource(
                TaskCreationOptions.RunContinuationsAsynchronously
            );
            var tasks = Enumerable
                .Range(0, 20)
                .Select(async _ =>
                {
                    await barrier.Task;
                    using var scope = provider.CreateScope();
                    return await scope
                        .ServiceProvider.GetRequiredService<IAthleteNumberGenerator>()
                        .NextAthleteNumberAsync(tenantId);
                })
                .ToArray();

            barrier.SetResult();
            var generated = await Task.WhenAll(tasks);

            generated.Should().HaveCount(20);
            generated.Distinct(StringComparer.Ordinal).Should().HaveCount(20);
            var expected = Enumerable.Range(5, 20).Select(i => $"ATH-{i:D5}").ToArray();
            generated
                .OrderBy(static x => x, StringComparer.Ordinal)
                .Should()
                .BeEquivalentTo(expected);
        }
        finally
        {
            using var cleanupScope = provider.CreateScope();
            var db = cleanupScope.ServiceProvider.GetRequiredService<CoreDbContext>();
            await db.CoreSequenceCounters.Where(c => c.TenantId == tenantId).ExecuteDeleteAsync();
        }
    }

    private static ServiceProvider BuildPostgreSqlCoreProvider(string connectionString)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMemoryCache();
        services.AddSingleton<ICacheService, MemoryCacheService>();
        services.AddScoped(_ =>
        {
            var opts = new DbContextOptionsBuilder<PostgreSqlCoreDbContext>()
                .UseNpgsql(connectionString)
                .Options;
            return new PostgreSqlCoreDbContext(
                opts,
                new DatabaseOptions { Provider = "PostgreSql", Schema = "core" }
            );
        });
        services.AddScoped<CoreDbContext>(sp => sp.GetRequiredService<PostgreSqlCoreDbContext>());
        services.AddSingleton<ISequenceGenerator, SequenceGenerator>();
        services.AddSingleton<IAthleteNumberGenerator, AthleteNumberGenerator>();
        return services.BuildServiceProvider();
    }

    private static ServiceProvider BuildSqlServerCoreProvider(string connectionString)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMemoryCache();
        services.AddSingleton<ICacheService, MemoryCacheService>();
        services.AddScoped(_ =>
        {
            var opts = new DbContextOptionsBuilder<SqlServerCoreDbContext>()
                .UseSqlServer(connectionString)
                .Options;
            return new SqlServerCoreDbContext(
                opts,
                new DatabaseOptions { Provider = "SqlServer", Schema = "core" }
            );
        });
        services.AddScoped<CoreDbContext>(sp => sp.GetRequiredService<SqlServerCoreDbContext>());
        services.AddSingleton<ISequenceGenerator, SequenceGenerator>();
        services.AddSingleton<IAthleteNumberGenerator, AthleteNumberGenerator>();
        return services.BuildServiceProvider();
    }

    private static ServiceProvider BuildOracleCoreProvider(string connectionString)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMemoryCache();
        services.AddSingleton<ICacheService, MemoryCacheService>();
        services.AddScoped(_ =>
        {
            var opts = new DbContextOptionsBuilder<OracleCoreDbContext>()
                .UseOracle(connectionString, o =>
                    o.UseOracleSQLCompatibility(OracleSQLCompatibility.DatabaseVersion19)
                )
                .Options;
            return new OracleCoreDbContext(
                opts,
                new DatabaseOptions { Provider = "Oracle", Schema = "CORE" }
            );
        });
        services.AddScoped<CoreDbContext>(sp => sp.GetRequiredService<OracleCoreDbContext>());
        services.AddSingleton<ISequenceGenerator, SequenceGenerator>();
        services.AddSingleton<IAthleteNumberGenerator, AthleteNumberGenerator>();
        return services.BuildServiceProvider();
    }

    private static ServiceProvider BuildPostgreSqlAcademyAndCoreProvider(
        string connectionString,
        ICurrentUser currentUser
    )
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMemoryCache();
        services.AddSingleton<ICacheService, MemoryCacheService>();
        services.AddSingleton<IIdEncryptionService>(_ => CreateTestIdEncryptionService());
        services.AddScoped(_ => currentUser);
        services.AddScoped<IIdempotencyContext, IdempotencyContext>();
        services.AddScoped(_ =>
        {
            var opts = new DbContextOptionsBuilder<PostgreSqlCoreDbContext>()
                .UseNpgsql(connectionString)
                .Options;
            return new PostgreSqlCoreDbContext(
                opts,
                new DatabaseOptions { Provider = "PostgreSql", Schema = "core" },
                currentUser
            );
        });
        services.AddScoped<CoreDbContext>(sp => sp.GetRequiredService<PostgreSqlCoreDbContext>());
        services.AddScoped(_ =>
        {
            var opts = new DbContextOptionsBuilder<PostgreSqlAcademyDbContext>()
                .UseNpgsql(connectionString)
                .Options;
            return new PostgreSqlAcademyDbContext(
                opts,
                new DatabaseOptions { Provider = "PostgreSql", Schema = "academy" },
                currentUser
            );
        });
        services.AddScoped<AcademyDbContext>(sp =>
            sp.GetRequiredService<PostgreSqlAcademyDbContext>()
        );
        services.AddModuleReceiptContext<CoreDbContext>("Core");
        services.AddModuleReceiptContext<AcademyDbContext>("Academy");
        services.AddScoped<IIdempotencyReceiptPurger, RegisteredModuleReceiptPurger>();
        return services.BuildServiceProvider();
    }

    private static ServiceProvider BuildNotificationPostgreSqlProvider(
        string connectionString,
        Guid tenantId,
        HashSet<Guid> validRecipients,
        INotificationHubClient clientProxy,
        IEmailQueue emailQueue
    )
    {
        var clients = Substitute.For<IHubClients<INotificationHubClient>>();
        clients.Group(Arg.Any<string>()).Returns(clientProxy);
        var hub = Substitute.For<IHubContext<NotificationHub, INotificationHubClient>>();
        hub.Clients.Returns(clients);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(currentUser);
        services.AddSingleton(hub);
        services.AddSingleton(CreateTestIdEncryptionService());
        services.AddSingleton(emailQueue);
        services.AddSingleton<ILogger<NotificationService>>(
            NullLogger<NotificationService>.Instance
        );
        services.AddScoped(_ =>
        {
            var opts = new DbContextOptionsBuilder<NotificationPostgreSqlTestContext>()
                .UseNpgsql(connectionString)
                .Options;
            return new NotificationPostgreSqlTestContext(
                opts,
                new DatabaseOptions { Provider = "PostgreSql", Schema = "identity" },
                tenantId,
                validRecipients,
                currentUser
            );
        });
        services.AddScoped<INotificationDbContext>(sp =>
            sp.GetRequiredService<NotificationPostgreSqlTestContext>()
        );
        services.AddScoped<INotificationService, NotificationService>();
        return services.BuildServiceProvider();
    }

    private static IIdEncryptionService CreateTestIdEncryptionService() =>
        new IdEncryptionService(
            Microsoft.Extensions.Options.Options.Create(
                new IdEncryptionOptions
                {
                    Key = "test-strong-encryption-key-material-32bytes!",
                    RejectPlaceholderKeysInProduction = false,
                }
            )
        );

    private static ModuleIdempotencyReceipt CreateTestReceipt(
        Guid tenantId,
        string actorKey,
        string operation,
        string keyHash,
        DateTime expiresAtUtc
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ActorKey = actorKey,
            Operation = operation,
            KeyHash = keyHash,
            PayloadHash = "payload-hash",
            Status = IdempotencyReceiptStatus.Completed,
            CreatedAtUtc = expiresAtUtc.AddDays(-30),
            ExpiresAtUtc = expiresAtUtc,
        };

    private static string GetApprovedPostgreSqlConnectionString()
    {
        var raw = Environment.GetEnvironmentVariable(PostgreSqlConnectionVar);
        Assert.False(string.IsNullOrWhiteSpace(raw), $"{PostgreSqlConnectionVar} is required.");
        var builder = new NpgsqlConnectionStringBuilder(raw);
        AssertLoopbackHost(builder.Host);
        AssertDisposableDatabaseName(builder.Database);
        return builder.ConnectionString;
    }

    private static string GetApprovedSqlServerConnectionString()
    {
        var raw = Environment.GetEnvironmentVariable(SqlServerConnectionVar);
        Assert.False(string.IsNullOrWhiteSpace(raw), $"{SqlServerConnectionVar} is required.");
        var builder = new SqlConnectionStringBuilder(raw);
        if (IsolatedLocalDb.IsMatch(builder, "Academy"))
            return builder.ConnectionString;

        var server = builder.DataSource;
        var isLoopback =
            server.Equals("localhost", StringComparison.OrdinalIgnoreCase)
            || (
                server.StartsWith("localhost,", StringComparison.OrdinalIgnoreCase)
                && ushort.TryParse(server["localhost,".Length..], out var port)
                && port != 0
            )
            || (
                server.StartsWith(@"localhost\", StringComparison.OrdinalIgnoreCase)
                && server.Length > @"localhost\".Length
                && server[@"localhost\".Length..]
                    .All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-')
            );
        Assert.True(
            isLoopback
                && builder.FailoverPartner.Length == 0
                && builder.AttachDBFilename.Length == 0,
            "SQL Server disposable tests require localhost or a dedicated Academy LocalDB target."
        );
        AssertDisposableDatabaseName(builder.InitialCatalog);
        return builder.ConnectionString;
    }

    private static string GetApprovedOracleConnectionString()
    {
        var raw = Environment.GetEnvironmentVariable(OracleConnectionVar);
        Assert.False(string.IsNullOrWhiteSpace(raw), $"{OracleConnectionVar} is required.");
        var builder = new DbConnectionStringBuilder { ConnectionString = raw };
        var dataSource = builder.TryGetValue("Data Source", out var ds) ? ds?.ToString() : null;
        Assert.True(
            !string.IsNullOrWhiteSpace(dataSource)
                && (
                    dataSource.Contains("localhost", StringComparison.OrdinalIgnoreCase)
                    || dataSource.Contains("127.0.0.1", StringComparison.OrdinalIgnoreCase)
                ),
            "Oracle disposable tests must target localhost/127.0.0.1."
        );
        return builder.ConnectionString;
    }

    private static void AssertLoopbackHost(string? host)
    {
        var isLoopback =
            string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase)
            || (IPAddress.TryParse(host, out var address) && IPAddress.IsLoopback(address));
        Assert.True(isLoopback, "Database concurrency tests require a loopback host.");
    }

    private static void AssertDisposableDatabaseName(string? database)
    {
        Assert.False(
            string.IsNullOrWhiteSpace(database)
                || string.Equals(database, "SCRIPE_UAT", StringComparison.OrdinalIgnoreCase)
                || string.Equals(
                    database,
                    "SCRIPE_CRM_DISPOSABLE_TEST",
                    StringComparison.OrdinalIgnoreCase
                ),
            "Tests must target an isolated disposable database, never SCRIPE_UAT or SCRIPE_CRM_DISPOSABLE_TEST."
        );
    }

    private sealed class NotificationPostgreSqlTestContext : BaseDbContext, INotificationDbContext
    {
        private readonly Guid _tenantId;
        private readonly HashSet<Guid> _validRecipients;

        public NotificationPostgreSqlTestContext(
            DbContextOptions<NotificationPostgreSqlTestContext> options,
            DatabaseOptions databaseOptions,
            Guid tenantId,
            HashSet<Guid> validRecipients,
            ICurrentUser? currentUser = null
        )
            : base(options, databaseOptions, currentUser)
        {
            _tenantId = tenantId;
            _validRecipients = validRecipients;
        }

        protected override string? ModuleName => "Identity";
        protected override string? Schema => "identity";

        public DbSet<UserNotification> UserNotifications => Set<UserNotification>();
        public DbSet<NotificationPreference> NotificationPreferences =>
            Set<NotificationPreference>();
        public DbSet<NotificationDispatchRecord> NotificationDispatchRecords =>
            Set<NotificationDispatchRecord>();

        protected override void ApplyConfigurations(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<UserNotification>(entity =>
            {
                entity.ToTable("UserNotifications");
                entity.HasKey(x => x.Id);
                entity.Property(n => n.Type).HasConversion<string>().HasMaxLength(20);
                entity.Property(n => n.Category).HasConversion<string>().HasMaxLength(20);
            });

            modelBuilder.Entity<NotificationPreference>(entity =>
            {
                entity.ToTable("NotificationPreferences");
                entity.HasKey(x => x.Id);
                entity.Property(p => p.Channel).HasConversion<string>().HasMaxLength(20);
                entity.Property(p => p.Category).HasConversion<string>().HasMaxLength(20);
                entity.Property(p => p.RowVersion).HasMaxLength(16).IsConcurrencyToken();
            });

            modelBuilder.Entity<NotificationDispatchRecord>(entity =>
            {
                entity.ToTable("NotificationDispatches");
                entity.HasKey(r => r.Id);
                entity.Property(r => r.DispatchKey).IsRequired().HasMaxLength(200);
                entity.Property(r => r.TargetType).HasConversion<string>().HasMaxLength(24);
                entity.Property(r => r.Category).HasConversion<string>().HasMaxLength(24);
                entity.Property(r => r.Status).HasConversion<string>().HasMaxLength(24);
                entity.Property(r => r.LastError).HasMaxLength(500);
                entity
                    .HasIndex(r => new
                    {
                        r.ScopeTenantId,
                        r.DispatchKey,
                        r.TargetUserId,
                    })
                    .IsUnique();
            });
        }

        public Task<List<Guid>> GetUserIdsByRoleAsync(
            Guid roleId,
            Guid? tenantId,
            CancellationToken ct = default
        ) => Task.FromResult(new List<Guid>());

        public Task<bool> IsRecipientInTenantScopeAsync(
            Guid recipientId,
            Guid? tenantId,
            CancellationToken ct = default
        ) => Task.FromResult(tenantId == _tenantId && _validRecipients.Contains(recipientId));

        public Task<List<Guid>> GetUserIdsByTenantAsync(
            Guid tenantId,
            CancellationToken ct = default
        ) => Task.FromResult(tenantId == _tenantId ? _validRecipients.ToList() : new List<Guid>());

        public Task<List<Guid>> GetAllUserIdsAsync(CancellationToken ct = default) =>
            Task.FromResult(_validRecipients.ToList());

        public Task<string?> GetRecipientEmailAsync(
            Guid recipientId,
            CancellationToken ct = default
        ) =>
            Task.FromResult<string?>(
                _validRecipients.Contains(recipientId) ? "qa-notif@example.test" : null
            );
    }

    public sealed class DisposablePostgreSqlFactAttribute : FactAttribute
    {
        public DisposablePostgreSqlFactAttribute()
        {
            if (
                string.IsNullOrWhiteSpace(
                    Environment.GetEnvironmentVariable(PostgreSqlConnectionVar)
                )
            )
            {
                Skip =
                    $"Set {PostgreSqlConnectionVar} to a loopback disposable PostgreSQL database.";
            }
        }
    }

    public sealed class DisposableSqlServerFactAttribute : FactAttribute
    {
        public DisposableSqlServerFactAttribute()
        {
            if (
                string.IsNullOrWhiteSpace(
                    Environment.GetEnvironmentVariable(SqlServerConnectionVar)
                )
            )
            {
                Skip =
                    $"Set {SqlServerConnectionVar} to a loopback disposable SQL Server database.";
            }
        }
    }

    public sealed class DisposableOracleFactAttribute : FactAttribute
    {
        public DisposableOracleFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(OracleConnectionVar)))
            {
                Skip = $"Set {OracleConnectionVar} to a loopback disposable Oracle PDB schema.";
            }
        }
    }
}

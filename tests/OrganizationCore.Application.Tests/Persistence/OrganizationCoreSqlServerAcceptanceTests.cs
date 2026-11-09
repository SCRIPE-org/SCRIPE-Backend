using System.Text.Json;
using Core.Application.Abstractions;
using Core.Domain.Events;
using Core.Infrastructure.Database;
using Core.Infrastructure.Outbox;
using Core.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Infrastructure.Persistence;
using OrganizationCore.Infrastructure.Persistence.Repositories;
using TestCommon.Authorization;

namespace OrganizationCore.Application.Tests.Persistence;

/// <summary>
/// Runtime compatibility check for OrganizationCore search on the supported SQL Server provider.
/// It only runs when an explicitly named disposable LocalDB connection is supplied.
/// </summary>
public sealed class OrganizationCoreSqlServerAcceptanceTests
{
    private const string ConnectionVariable = "SCRIPE_ORGCORE_SQLSERVER_TEST";
    private const string ApprovedDatabase = "SCRIPE_SHARED_SF_ORGCORE_SQLSERVER_TEST";

    /// <summary>
    /// Verifies failed-save retry audit coalescing against the supported SQL Server provider.
    /// </summary>
    [OrganizationCoreSqlServerFact]
    public async Task Sql_server_failed_save_retry_coalesces_the_committed_audit_snapshot()
    {
        var connectionString = GetApprovedLocalDbConnection();
        var tenantId = Guid.NewGuid();
        var legalEntityId = Guid.NewGuid();
        var initialName = $"Synthetic failed-save entity {Guid.NewGuid():N}";
        var latestName = $"Synthetic committed entity {Guid.NewGuid():N}";
        var currentUser = FakeCurrentUser.Authenticated().ForTenant(tenantId);
        using var services = new ServiceCollection()
            .AddSingleton<ICurrentUser>(currentUser)
            .BuildServiceProvider();
        var auditInterceptor = new AuditableEntityInterceptor(
            services.GetRequiredService<IServiceScopeFactory>()
        );
        var transactionInterceptor = new AuditableEntityTransactionInterceptor(auditInterceptor);
        var failureInterceptor = new FailOnceLegalEntitySaveInterceptor(legalEntityId);
        var databaseOptions = new DatabaseOptions
        {
            Mode = "Single",
            Provider = "SqlServer",
            ConnectionString = connectionString,
            EnableRetryOnFailure = false,
        };
        var options = new DbContextOptionsBuilder<SqlServerOrganizationCoreDbContext>()
            .UseSqlServer(
                connectionString,
                provider =>
                    provider.MigrationsAssembly(
                        typeof(SqlServerOrganizationCoreDbContext).Assembly.GetName().Name
                    )
            )
            .AddInterceptors(auditInterceptor, transactionInterceptor, failureInterceptor)
            .Options;

        try
        {
            await using (
                var migrationContext = new SqlServerOrganizationCoreDbContext(
                    options,
                    databaseOptions,
                    currentUser
                )
            )
                await migrationContext.Database.MigrateAsync();

            using (
                var initializerServices = new ServiceCollection()
                    .AddScoped<SqlServerOrganizationCoreDbContext>(
                        _ => new SqlServerOrganizationCoreDbContext(
                            options,
                            databaseOptions,
                            currentUser
                        )
                    )
                    .BuildServiceProvider()
            )
            {
                var initializer = new OutboxTableInitializer(
                    initializerServices.GetRequiredService<IServiceScopeFactory>(),
                    new OutboxContextRegistry([
                        new OutboxContextRegistration(typeof(SqlServerOrganizationCoreDbContext)),
                    ]),
                    NullLogger<OutboxTableInitializer>.Instance
                );
                await initializer.EnsureAllTablesAsync();
            }

            await using (
                var context = new SqlServerOrganizationCoreDbContext(
                    options,
                    databaseOptions,
                    currentUser
                )
            )
            {
                var legalEntity = new LegalEntity
                {
                    Id = legalEntityId,
                    TenantId = tenantId,
                    Name = initialName,
                    Country = "EG",
                };
                context.LegalEntities.Add(legalEntity);
                await Assert.ThrowsAsync<InvalidOperationException>(() =>
                    context.SaveChangesAsync()
                );

                legalEntity.Name = latestName;
                await context.SaveChangesAsync();
            }

            await using var verification = new SqlServerOrganizationCoreDbContext(
                options,
                databaseOptions,
                currentUser
            );
            var persistedEntity = await verification
                .LegalEntities.IgnoreQueryFilters()
                .AsNoTracking()
                .SingleAsync(entity => entity.Id == legalEntityId);
            Assert.Equal(latestName, persistedEntity.Name);

            var auditMessages = verification
                .OutboxMessages.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(message =>
                    message.Type == typeof(EntityChangeAuditCommittedEvent).AssemblyQualifiedName
                )
                .AsEnumerable()
                .Select(message => new
                {
                    Message = message,
                    Event = JsonSerializer.Deserialize<EntityChangeAuditCommittedEvent>(
                        message.Content,
                        new JsonSerializerOptions
                        {
                            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                        }
                    ),
                })
                .ToArray();
            var matching = Assert.Single(
                auditMessages,
                item => item.Event?.AuditLog.EntityId == legalEntityId.ToString("D")
            );

            Assert.Equal(matching.Event!.EventId, matching.Message.Id);
            Assert.Equal("Create", matching.Event.AuditLog.EventType);
            Assert.Contains(latestName, matching.Event.AuditLog.NewValues);
            Assert.DoesNotContain(initialName, matching.Event.AuditLog.NewValues);
        }
        finally
        {
            await using var cleanup = new SqlServerOrganizationCoreDbContext(
                options,
                databaseOptions,
                currentUser
            );
            var eventMessages = await cleanup
                .OutboxMessages.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(message =>
                    message.Type == typeof(EntityChangeAuditCommittedEvent).AssemblyQualifiedName
                )
                .ToListAsync();
            var eventIds = eventMessages
                .Where(message =>
                    JsonSerializer
                        .Deserialize<EntityChangeAuditCommittedEvent>(
                            message.Content,
                            new JsonSerializerOptions
                            {
                                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                            }
                        )
                        ?.AuditLog.EntityId == legalEntityId.ToString("D")
                )
                .Select(message => message.Id)
                .ToArray();
            if (eventIds.Length > 0)
                await cleanup
                    .OutboxMessages.IgnoreQueryFilters()
                    .Where(message => eventIds.Contains(message.Id))
                    .ExecuteDeleteAsync();

            await cleanup
                .LegalEntities.IgnoreQueryFilters()
                .Where(entity => entity.Id == legalEntityId)
                .ExecuteDeleteAsync();
        }
    }

    [OrganizationCoreSqlServerFact]
    public async Task Sql_server_migrations_and_fuzzy_branch_search_work_on_localdb()
    {
        var connectionString = GetApprovedLocalDbConnection();
        var options = new DbContextOptionsBuilder<SqlServerOrganizationCoreDbContext>()
            .UseSqlServer(
                connectionString,
                provider =>
                    provider.MigrationsAssembly(
                        typeof(SqlServerOrganizationCoreDbContext).Assembly.GetName().Name
                    )
            )
            .Options;
        var databaseOptions = new DatabaseOptions
        {
            Mode = "Single",
            Provider = "SqlServer",
            ConnectionString = connectionString,
            EnableRetryOnFailure = false,
        };

        await using var context = new SqlServerOrganizationCoreDbContext(options, databaseOptions);
        await context.Database.MigrateAsync();
        await using var transaction = await context.Database.BeginTransactionAsync();

        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var entity = new LegalEntity
        {
            Id = Guid.NewGuid(),
            Name = $"Search entity {Guid.NewGuid():N}",
            Country = "EG",
            CreatedAt = DateTime.UtcNow,
            CreatedBy = actorId,
        };
        var unit = new BusinessUnit
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Name = $"Search unit {Guid.NewGuid():N}",
            LegalEntityId = entity.Id,
            LegalEntityNavigation = entity,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = actorId,
        };
        var branch = new Branch
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Name = "Cairo Sports Branch",
            BusinessUnitId = unit.Id,
            BusinessUnitNavigation = unit,
            TimeZone = "Africa/Cairo",
            CreatedAt = DateTime.UtcNow,
            CreatedBy = actorId,
        };

        context.AddRange(entity, unit, branch);
        await context.SaveChangesAsync();

        var repository = new BranchRepository(context);
        var result = await repository.GetFuzzyLookupPagedAsync(
            page: 1,
            pageSize: 20,
            search: "Cairp Sports Branch",
            tenantIds: [tenantId],
            includePlatformRows: false
        );

        Assert.Equal(1, result.TotalCount);
        Assert.Equal([branch.Id], result.Items.Select(item => item.Id));
        Assert.Equal("cairo sports branch", branch.NormalizedSearchName);
        Assert.NotEmpty(
            await context
                .BranchSearchTerms.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(term => term.BranchId == branch.Id)
                .Select(term => term.Term)
                .ToListAsync()
        );

        var arabicBranch = new Branch
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Name = "فرع القاهرة",
            BusinessUnitId = unit.Id,
            BusinessUnitNavigation = unit,
            TimeZone = "Africa/Cairo",
            CreatedAt = DateTime.UtcNow,
            CreatedBy = actorId,
        };
        context.Branches.Add(arabicBranch);
        await context.SaveChangesAsync();

        var protectedArabicResult = await repository.GetFuzzyLookupPagedAsync(
            page: 1,
            pageSize: 20,
            search: "فرع القاهره",
            tenantIds: [tenantId],
            includePlatformRows: false
        );

        Assert.DoesNotContain(protectedArabicResult.Items, item => item.Id == arabicBranch.Id);
        Assert.Equal(0, protectedArabicResult.TotalCount);

        var legacyBranch = new Branch
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Name = "Alexandria Legacy Branch",
            BusinessUnitId = unit.Id,
            BusinessUnitNavigation = unit,
            TimeZone = "Africa/Cairo",
            CreatedAt = DateTime.UtcNow,
            CreatedBy = actorId,
        };
        context.Branches.Add(legacyBranch);
        await context.SaveChangesAsync();
        await context
            .BranchSearchTerms.IgnoreQueryFilters()
            .Where(term => term.BranchId == legacyBranch.Id)
            .ExecuteDeleteAsync();
        await context
            .Branches.IgnoreQueryFilters()
            .Where(candidate => candidate.Id == legacyBranch.Id)
            .ExecuteUpdateAsync(update =>
                update
                    .SetProperty(candidate => candidate.NormalizedSearchName, (string?)null)
                    .SetProperty(candidate => candidate.SearchProfileVersion, (int?)null)
                    .SetProperty(
                        candidate => EF.Property<int?>(candidate, "CandidateIndexVersion"),
                        (int?)null
                    )
            );

        Assert.Equal(1, await repository.BackfillNormalizedSearchNamesAsync(batchSize: 1));
        Assert.Equal(
            BranchSearchCandidateTerms.CurrentIndexVersion,
            await context
                .Branches.IgnoreQueryFilters()
                .Where(candidate => candidate.Id == legacyBranch.Id)
                .Select(candidate => EF.Property<int?>(candidate, "CandidateIndexVersion"))
                .SingleAsync()
        );
        Assert.Contains(
            BranchSearchCandidateTerms.CurrentIndexMarker,
            await context
                .BranchSearchTerms.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(term => term.BranchId == legacyBranch.Id)
                .Select(term => term.Term)
                .ToListAsync()
        );

        await transaction.RollbackAsync();
    }

    /// <summary>
    /// Verifies that the OrganizationCore schema transfer can be rolled back and reapplied without losing existing rows.
    /// </summary>
    [OrganizationCoreSqlServerFact]
    public async Task Sql_server_schema_transfer_rollback_and_reapply_preserve_existing_data()
    {
        var connectionString = GetApprovedLocalDbConnection();
        var options = new DbContextOptionsBuilder<SqlServerOrganizationCoreDbContext>()
            .UseSqlServer(
                connectionString,
                provider =>
                    provider.MigrationsAssembly(
                        typeof(SqlServerOrganizationCoreDbContext).Assembly.GetName().Name
                    )
            )
            .Options;
        var databaseOptions = new DatabaseOptions
        {
            Mode = "Single",
            Provider = "SqlServer",
            ConnectionString = connectionString,
            EnableRetryOnFailure = false,
        };

        await using var context = new SqlServerOrganizationCoreDbContext(options, databaseOptions);
        await context.Database.MigrateAsync();

        const string cutoverMigration = "20261016173000_MoveOrganizationCoreTablesToSchema";
        var migrationIds = context.Database.GetMigrations().ToArray();
        var cutoverIndex = Array.IndexOf(migrationIds, cutoverMigration);
        Assert.True(
            cutoverIndex > 0,
            $"Expected {cutoverMigration} to follow an existing migration."
        );
        var previousMigration = migrationIds[cutoverIndex - 1];
        var migrator = context.Database.GetService<IMigrator>();

        var entity = new LegalEntity
        {
            Id = Guid.NewGuid(),
            Name = $"Migration rollback {Guid.NewGuid():N}",
            Country = "EG",
            CreatedAt = DateTime.UtcNow,
            CreatedBy = Guid.NewGuid(),
        };

        try
        {
            context.LegalEntities.Add(entity);
            await context.SaveChangesAsync();

            await migrator.MigrateAsync(previousMigration);
            context.ChangeTracker.Clear();

            Assert.True(
                await context
                    .Database.SqlQueryRaw<bool>(
                        """
                        SELECT CASE WHEN OBJECT_ID(N'[dbo].[LegalEntities]', N'U') IS NOT NULL
                            THEN CAST(1 AS bit) ELSE CAST(0 AS bit) END AS [Value]
                        """
                    )
                    .SingleAsync()
            );
            Assert.False(
                await context
                    .Database.SqlQueryRaw<bool>(
                        """
                        SELECT CASE WHEN OBJECT_ID(N'[organizationcore].[LegalEntities]', N'U') IS NOT NULL
                            THEN CAST(1 AS bit) ELSE CAST(0 AS bit) END AS [Value]
                        """
                    )
                    .SingleAsync()
            );
            Assert.Equal(
                entity.Name,
                await context
                    .Database.SqlQuery<string>(
                        $"SELECT [Name] AS [Value] FROM [dbo].[LegalEntities] WHERE [Id] = {entity.Id}"
                    )
                    .SingleAsync()
            );

            await migrator.MigrateAsync();
            context.ChangeTracker.Clear();

            Assert.True(
                await context
                    .Database.SqlQueryRaw<bool>(
                        """
                        SELECT CASE WHEN OBJECT_ID(N'[organizationcore].[LegalEntities]', N'U') IS NOT NULL
                            THEN CAST(1 AS bit) ELSE CAST(0 AS bit) END AS [Value]
                        """
                    )
                    .SingleAsync()
            );
            Assert.False(
                await context
                    .Database.SqlQueryRaw<bool>(
                        """
                        SELECT CASE WHEN OBJECT_ID(N'[dbo].[LegalEntities]', N'U') IS NOT NULL
                            THEN CAST(1 AS bit) ELSE CAST(0 AS bit) END AS [Value]
                        """
                    )
                    .SingleAsync()
            );
            Assert.Equal(
                entity.Name,
                await context
                    .LegalEntities.AsNoTracking()
                    .Where(candidate => candidate.Id == entity.Id)
                    .Select(candidate => candidate.Name)
                    .SingleAsync()
            );
        }
        finally
        {
            await migrator.MigrateAsync();
            context.ChangeTracker.Clear();
            await context
                .LegalEntities.IgnoreQueryFilters()
                .Where(candidate => candidate.Id == entity.Id)
                .ExecuteDeleteAsync();
        }
    }

    /// <summary>
    /// Verifies the schema transfer refuses a destination collision and rolls back earlier table moves.
    /// </summary>
    [OrganizationCoreSqlServerFact]
    public async Task Sql_server_schema_transfer_collision_aborts_without_partial_moves()
    {
        var connectionString = GetApprovedLocalDbConnection();
        var options = new DbContextOptionsBuilder<SqlServerOrganizationCoreDbContext>()
            .UseSqlServer(
                connectionString,
                provider =>
                    provider.MigrationsAssembly(
                        typeof(SqlServerOrganizationCoreDbContext).Assembly.GetName().Name
                    )
            )
            .Options;
        var databaseOptions = new DatabaseOptions
        {
            Mode = "Single",
            Provider = "SqlServer",
            ConnectionString = connectionString,
            EnableRetryOnFailure = false,
        };

        await using var context = new SqlServerOrganizationCoreDbContext(options, databaseOptions);
        await context.Database.MigrateAsync();

        const string cutoverMigration = "20261016173000_MoveOrganizationCoreTablesToSchema";
        var migrationIds = context.Database.GetMigrations().ToArray();
        var cutoverIndex = Array.IndexOf(migrationIds, cutoverMigration);
        Assert.True(
            cutoverIndex > 0,
            $"Expected {cutoverMigration} to follow an existing migration."
        );
        var migrator = context.Database.GetService<IMigrator>();
        var previousMigration = migrationIds[cutoverIndex - 1];

        try
        {
            await migrator.MigrateAsync(previousMigration);
            await context.Database.ExecuteSqlRawAsync(
                """
                SELECT TOP (0) * INTO [organizationcore].[LegalEntities]
                FROM [dbo].[LegalEntities];
                """
            );

            var error = await Assert.ThrowsAsync<SqlException>(() => migrator.MigrateAsync());

            Assert.Equal(51000, error.Number);
            Assert.True(
                await context
                    .Database.SqlQueryRaw<bool>(
                        """
                        SELECT CASE WHEN OBJECT_ID(N'[dbo].[Branches]', N'U') IS NOT NULL
                            THEN CAST(1 AS bit) ELSE CAST(0 AS bit) END AS [Value]
                        """
                    )
                    .SingleAsync()
            );
            Assert.False(
                await context
                    .Database.SqlQueryRaw<bool>(
                        """
                        SELECT CASE WHEN OBJECT_ID(N'[organizationcore].[Branches]', N'U') IS NOT NULL
                            THEN CAST(1 AS bit) ELSE CAST(0 AS bit) END AS [Value]
                        """
                    )
                    .SingleAsync()
            );
        }
        finally
        {
            await context.Database.ExecuteSqlRawAsync(
                """
                IF OBJECT_ID(N'[organizationcore].[LegalEntities]', N'U') IS NOT NULL
                    DROP TABLE [organizationcore].[LegalEntities];
                """
            );
            await migrator.MigrateAsync();
        }
    }

    private static string GetApprovedLocalDbConnection()
    {
        var connectionString = Environment.GetEnvironmentVariable(ConnectionVariable);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Set {ConnectionVariable} to the approved disposable LocalDB database."
            );
        }

        var builder = new SqlConnectionStringBuilder(connectionString);
        if (
            !builder.DataSource.Contains("(localdb)", StringComparison.OrdinalIgnoreCase)
            || !string.Equals(builder.InitialCatalog, ApprovedDatabase, StringComparison.Ordinal)
            || !builder.IntegratedSecurity
        )
        {
            throw new InvalidOperationException(
                $"{ConnectionVariable} must use LocalDB, integrated security, and database {ApprovedDatabase}."
            );
        }

        return connectionString;
    }

    private sealed class FailOnceLegalEntitySaveInterceptor(Guid legalEntityId)
        : SaveChangesInterceptor
    {
        private int _failed;

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default
        )
        {
            if (
                eventData
                    .Context?.ChangeTracker.Entries<LegalEntity>()
                    .Any(entry =>
                        entry.Entity.Id == legalEntityId && entry.State == EntityState.Added
                    ) == true
                && Interlocked.Exchange(ref _failed, 1) == 0
            )
            {
                throw new InvalidOperationException(
                    "Synthetic pre-write failure for audit retry acceptance."
                );
            }

            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }
}

public sealed class OrganizationCoreSqlServerFactAttribute : FactAttribute
{
    public OrganizationCoreSqlServerFactAttribute()
    {
        if (
            string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable("SCRIPE_ORGCORE_SQLSERVER_TEST")
            )
        )
        {
            Skip =
                "Set SCRIPE_ORGCORE_SQLSERVER_TEST to the approved disposable loopback LocalDB database to run this acceptance fact.";
        }
    }
}

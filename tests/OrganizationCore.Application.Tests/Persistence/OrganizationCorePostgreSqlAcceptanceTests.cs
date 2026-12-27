using System.Data.Common;
using System.Diagnostics;
using System.Net;
using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Search;
using Core.Application.Services;
using Core.Domain.Events;
using Core.Infrastructure.Database;
using Core.Infrastructure.Outbox;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using NpgsqlTypes;
using NSubstitute;
using OrganizationCore.Application.Commands;
using OrganizationCore.Application.Services;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Infrastructure.Persistence;
using OrganizationCore.Infrastructure.Persistence.Entities;
using OrganizationCore.Infrastructure.Persistence.Repositories;
using TestCommon.Authorization;
using Xunit.Abstractions;

namespace OrganizationCore.Application.Tests.Persistence;

public sealed class OrganizationCorePostgreSqlAcceptanceTests
{
    public const string ConnectionVariable = "SCRIPE_ORGCORE_POSTGRESQL_TEST";
    public const string ApprovedDevelopmentHostVariable =
        "SCRIPE_ORGCORE_POSTGRESQL_APPROVED_TEST_HOST";
    private const string ApprovedDatabase = "SCRIPE_SHARED_SF_ORGCORE_OUTBOX_TEST";
    private readonly ITestOutputHelper _output;

    public OrganizationCorePostgreSqlAcceptanceTests(ITestOutputHelper output) => _output = output;

    [OrganizationCorePostgreSqlFact]
    public async Task Failed_save_retry_coalesces_audit_snapshot_in_organizationcore_context()
    {
        var connectionString = Environment.GetEnvironmentVariable(ConnectionVariable)!;
        AssertApprovedConnection(connectionString);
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
            Mode = "Multi",
            Provider = "PostgreSql",
            ConnectionString = connectionString,
            EnableRetryOnFailure = false,
        };
        var options = new DbContextOptionsBuilder<PostgreSqlOrganizationCoreDbContext>()
            .UseNpgsql(connectionString, provider =>
                provider.MigrationsAssembly(
                    typeof(PostgreSqlOrganizationCoreDbContext).Assembly.GetName().Name
                )
            )
            .AddInterceptors(auditInterceptor, transactionInterceptor, failureInterceptor)
            .Options;

        try
        {
            await using (
                var migrationContext = new PostgreSqlOrganizationCoreDbContext(
                    options,
                    databaseOptions,
                    currentUser
                )
            )
                await migrationContext.Database.MigrateAsync();

            using (
                var initializerServices = new ServiceCollection()
                    .AddScoped<PostgreSqlOrganizationCoreDbContext>(
                        _ => new PostgreSqlOrganizationCoreDbContext(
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
                        new OutboxContextRegistration(typeof(PostgreSqlOrganizationCoreDbContext)),
                    ]),
                    NullLogger<OutboxTableInitializer>.Instance
                );
                await initializer.EnsureAllTablesAsync();
            }

            await using (
                var context = new PostgreSqlOrganizationCoreDbContext(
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

            await using var verification = new PostgreSqlOrganizationCoreDbContext(
                options,
                databaseOptions,
                currentUser
            );
            var persistedEntity = await verification
                .LegalEntities.IgnoreQueryFilters()
                .AsNoTracking()
                .SingleAsync(entity => entity.Id == legalEntityId);
            Assert.Equal(latestName, persistedEntity.Name);

            var auditMessages = await verification
                .OutboxMessages.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(message =>
                    message.Type == typeof(EntityChangeAuditCommittedEvent).AssemblyQualifiedName
                )
                .ToListAsync();
            var matching = Assert.Single(
                auditMessages.Select(message => new
                {
                    Message = message,
                    Event = JsonSerializer.Deserialize<EntityChangeAuditCommittedEvent>(
                        message.Content,
                        new JsonSerializerOptions
                        {
                            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                        }
                    ),
                }),
                item => item.Event?.AuditLog.EntityId == legalEntityId.ToString("D")
            );

            Assert.Equal(matching.Event!.EventId, matching.Message.Id);
            Assert.Equal("Create", matching.Event.AuditLog.EventType);
            Assert.Contains(latestName, matching.Event.AuditLog.NewValues);
            Assert.DoesNotContain(initialName, matching.Event.AuditLog.NewValues);
            _output.WriteLine("organizationcore_failed_save_retry_audit_events=1");
        }
        finally
        {
            await using var cleanup = new PostgreSqlOrganizationCoreDbContext(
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

    [OrganizationCorePostgreSqlFact]
    public async Task Branch_search_runs_against_postgresql_and_is_transactionally_isolated()
    {
        var connectionString = Environment.GetEnvironmentVariable(ConnectionVariable);
        Assert.False(
            string.IsNullOrWhiteSpace(connectionString),
            $"Set {ConnectionVariable} to the approved isolated test database."
        );
        AssertApprovedConnection(connectionString);
        var databaseOptions = new DatabaseOptions
        {
            Mode = "Multi",
            Provider = "PostgreSql",
            ConnectionString = connectionString,
            EnableRetryOnFailure = false,
        };
        var options = new DbContextOptionsBuilder<PostgreSqlOrganizationCoreDbContext>()
            .UseNpgsql(connectionString, provider =>
                provider.MigrationsAssembly(
                    typeof(PostgreSqlOrganizationCoreDbContext).Assembly.GetName().Name
                )
            )
            .Options;

        await using var context = new PostgreSqlOrganizationCoreDbContext(options, databaseOptions);
        await context.Database.MigrateAsync();
        await context.Database.OpenConnectionAsync();
        try
        {
            _output.WriteLine(
                $"postgresql_server_version={context.Database.GetDbConnection().ServerVersion}"
            );
        }
        finally
        {
            await context.Database.CloseConnectionAsync();
        }
        await using var transaction = await context.Database.BeginTransactionAsync();

        var legalEntity = new LegalEntity
        {
            Id = Guid.NewGuid(),
            Name = "PostgreSQL Search Acceptance",
            Country = "EG",
        };
        var businessUnit = new BusinessUnit
        {
            Id = Guid.NewGuid(),
            Name = "PostgreSQL Search Acceptance",
            LegalEntityId = legalEntity.Id,
            LegalEntityNavigation = legalEntity,
        };
        var branchId = Guid.Parse("00000000-0000-0000-0000-000000000001");
        Assert.False(
            await context.Branches.IgnoreQueryFilters().AnyAsync(branch => branch.Id == branchId)
        );
        var uniqueSearchTerm = $"acceptance-{Guid.NewGuid():N}";
        var branchName = $"إدارة القاهرة Café {uniqueSearchTerm}";
        var branch = new Branch
        {
            Id = branchId,
            Name = branchName,
            BusinessUnitId = businessUnit.Id,
            BusinessUnitNavigation = businessUnit,
            TimeZone = "Africa/Cairo",
        };
        var emptyNameBranch = new Branch
        {
            Id = Guid.NewGuid(),
            Name = string.Empty,
            BusinessUnitId = businessUnit.Id,
            BusinessUnitNavigation = businessUnit,
            TimeZone = "Africa/Cairo",
        };
        Assert.True(
            MultilingualSearchNormalizer.TryNormalize(
                "فرع احمدى قديم",
                out var legacyNormalized,
                MultilingualSearchNormalizer.LegacyProfileVersion
            )
        );
        var legacyBranch = new Branch
        {
            Id = Guid.NewGuid(),
            Name = "فرع احمدى قديم",
            NormalizedSearchName = legacyNormalized.Value,
            SearchProfileVersion = legacyNormalized.ProfileVersion,
            BusinessUnitId = businessUnit.Id,
            BusinessUnitNavigation = businessUnit,
            TimeZone = "Africa/Cairo",
        };

        context.AddRange(legalEntity, businessUnit, branch, emptyNameBranch, legacyBranch);
        await context.SaveChangesAsync();

        Assert.True(
            await context
                .BranchSearchTerms.IgnoreQueryFilters()
                .AnyAsync(term =>
                    term.BranchId == emptyNameBranch.Id
                    && term.ProfileVersion == MultilingualSearchNormalizer.CurrentProfileVersion
                    && term.Term == BranchSearchCandidateTerms.CurrentIndexMarker
                )
        );

        Assert.True(
            MultilingualSearchNormalizer.TryNormalize(
                branchName,
                out var previousProfileName,
                MultilingualSearchNormalizer.PreviousProfileVersion
            )
        );
        await context
            .BranchSearchTerms.IgnoreQueryFilters()
            .Where(term => term.BranchId == branchId)
            .ExecuteDeleteAsync();
        foreach (
            var trackedTerm in context
                .ChangeTracker.Entries<BranchSearchTerm>()
                .Where(entry => entry.Entity.BranchId == branchId)
                .ToArray()
        )
        {
            trackedTerm.State = EntityState.Detached;
        }

        await context
            .Branches.IgnoreQueryFilters()
            .Where(candidate => candidate.Id == branchId)
            .ExecuteUpdateAsync(update =>
                update
                    .SetProperty(
                        candidate => candidate.NormalizedSearchName,
                        (string?)previousProfileName.Value
                    )
                    .SetProperty(
                        candidate => candidate.SearchProfileVersion,
                        (int?)previousProfileName.ProfileVersion
                    )
                    .SetProperty(
                        candidate => EF.Property<int?>(candidate, "CandidateIndexVersion"),
                        (int?)BranchSearchCandidateTerms.CurrentIndexVersion
                    )
            );
        await context.Entry(branch).ReloadAsync();
        context.BranchSearchTerms.AddRange(
            BranchSearchCandidateTerms
                .BuildIndexTerms(previousProfileName.Tokens)
                .Select(term => new BranchSearchTerm
                {
                    BranchId = branchId,
                    TenantId = branch.TenantId,
                    ProfileVersion = previousProfileName.ProfileVersion,
                    Term = term,
                })
        );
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
                    .SetProperty(
                        candidate => candidate.NormalizedSearchName,
                        legacyNormalized.Value
                    )
                    .SetProperty(
                        candidate => candidate.SearchProfileVersion,
                        legacyNormalized.ProfileVersion
                    )
            );

        var repository = new BranchRepository(context);
        var preBackfillSearch = await repository.GetPagedAsync(
            1,
            10,
            $"ادارة القاهرة cafe {uniqueSearchTerm}"
        );
        Assert.Equal(1, preBackfillSearch.TotalCount);
        Assert.Collection(preBackfillSearch.Items, item => Assert.Equal(branchId, item.Id));
        var preBackfillFuzzySearch = await repository.GetFuzzyLookupPagedAsync(
            1,
            10,
            $"ادارة القاهرة cafe {uniqueSearchTerm}",
            tenantIds: null,
            includePlatformRows: true
        );
        Assert.Equal(1, preBackfillFuzzySearch.TotalCount);
        Assert.Collection(preBackfillFuzzySearch.Items, item => Assert.Equal(branchId, item.Id));

        var platformOperator = Substitute.For<ICurrentUser>();
        platformOperator.IsSuperUser.Returns(true);
        var backfillResult = await new BackfillBranchSearchNamesCommandHandler(
            repository,
            platformOperator
        ).Handle(new BackfillBranchSearchNamesCommand(1), CancellationToken.None);
        Assert.True(backfillResult.IsSuccess);
        Assert.Equal(1, backfillResult.Value);
        var backfilled = await context
            .Branches.IgnoreQueryFilters()
            .SingleAsync(candidate => candidate.Id == branchId);
        Assert.Equal(
            MultilingualSearchNormalizer.CurrentProfileVersion,
            backfilled.SearchProfileVersion
        );
        Assert.NotNull(backfilled.NormalizedSearchName);
        Assert.Equal(
            BranchSearchCandidateTerms.CurrentIndexVersion,
            await context
                .Branches.IgnoreQueryFilters()
                .Where(candidate => candidate.Id == branchId)
                .Select(candidate => EF.Property<int?>(candidate, "CandidateIndexVersion"))
                .SingleAsync()
        );

        var (items, totalCount) = await repository.GetPagedAsync(
            1,
            10,
            $"ادارة القاهرة cafe {uniqueSearchTerm}"
        );

        Assert.Equal(1, totalCount);
        var item = Assert.Single(items);
        Assert.Equal(branchId, item.Id);
        var postBackfillFuzzySearch = await repository.GetFuzzyLookupPagedAsync(
            1,
            10,
            $"ادارة القاهرة cafe {uniqueSearchTerm}",
            tenantIds: null,
            includePlatformRows: true
        );
        Assert.Equal(1, postBackfillFuzzySearch.TotalCount);
        Assert.Collection(postBackfillFuzzySearch.Items, item => Assert.Equal(branchId, item.Id));

        var (legacyItems, legacyCount) = await repository.GetPagedAsync(1, 10, "احمدى");
        Assert.Equal(1, legacyCount);
        var legacyItem = Assert.Single(legacyItems);
        Assert.Equal(legacyBranch.Id, legacyItem.Id);
        await transaction.RollbackAsync();
    }

    [OrganizationCorePostgreSqlFact]
    public async Task Punctuation_only_search_treats_postgresql_wildcards_as_literal_text()
    {
        var connectionString = Environment.GetEnvironmentVariable(ConnectionVariable);
        Assert.False(
            string.IsNullOrWhiteSpace(connectionString),
            $"Set {ConnectionVariable} to the approved isolated test database."
        );
        AssertApprovedConnection(connectionString);
        var tenantId = Guid.NewGuid();

        var databaseOptions = new DatabaseOptions
        {
            Mode = "Multi",
            Provider = "PostgreSql",
            ConnectionString = connectionString,
            EnableRetryOnFailure = false,
        };
        var options = new DbContextOptionsBuilder<PostgreSqlOrganizationCoreDbContext>()
            .UseNpgsql(connectionString, provider =>
                provider.MigrationsAssembly(
                    typeof(PostgreSqlOrganizationCoreDbContext).Assembly.GetName().Name
                )
            )
            .Options;

        await using var context = new PostgreSqlOrganizationCoreDbContext(
            options,
            databaseOptions,
            FakeCurrentUser.Authenticated().ForTenant(tenantId)
        );
        await context.Database.MigrateAsync();
        await using var transaction = await context.Database.BeginTransactionAsync();

        var legalEntity = new LegalEntity
        {
            Id = Guid.NewGuid(),
            Name = "PostgreSQL wildcard acceptance",
            Country = "EG",
        };
        var businessUnit = new BusinessUnit
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Name = "PostgreSQL wildcard acceptance",
            LegalEntityId = legalEntity.Id,
            LegalEntityNavigation = legalEntity,
        };
        var literalPercent = new Branch
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Name = "%",
            BusinessUnitId = businessUnit.Id,
            BusinessUnitNavigation = businessUnit,
            TimeZone = "Africa/Cairo",
        };
        var percentDecoy = new Branch
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Name = "%X",
            BusinessUnitId = businessUnit.Id,
            BusinessUnitNavigation = businessUnit,
            TimeZone = "Africa/Cairo",
        };
        var literalUnderscore = new Branch
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Name = "_",
            BusinessUnitId = businessUnit.Id,
            BusinessUnitNavigation = businessUnit,
            TimeZone = "Africa/Cairo",
        };
        var underscoreDecoy = new Branch
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Name = "_X",
            BusinessUnitId = businessUnit.Id,
            BusinessUnitNavigation = businessUnit,
            TimeZone = "Africa/Cairo",
        };

        context.AddRange(
            legalEntity,
            businessUnit,
            literalPercent,
            percentDecoy,
            literalUnderscore,
            underscoreDecoy
        );
        await context.SaveChangesAsync();

        var repository = new BranchRepository(context);
        var (percentItems, percentCount, percentMayHaveMore) =
            await repository.GetFuzzyLookupPagedAsync(
                1,
                10,
                "%",
                [tenantId],
                includePlatformRows: false,
                CancellationToken.None
            );
        var (underscoreItems, underscoreCount, underscoreMayHaveMore) =
            await repository.GetFuzzyLookupPagedAsync(
                1,
                10,
                "_",
                [tenantId],
                includePlatformRows: false,
                CancellationToken.None
            );

        Assert.Equal(1, percentCount);
        Assert.False(percentMayHaveMore);
        var item = Assert.Single(percentItems);
        Assert.Equal(literalPercent.Id, item.Id);
        Assert.Equal(1, underscoreCount);
        Assert.False(underscoreMayHaveMore);
        var underscoreItem = Assert.Single(underscoreItems);
        Assert.Equal(literalUnderscore.Id, underscoreItem.Id);
        await transaction.RollbackAsync();
    }

    [OrganizationCorePostgreSqlFact]
    public async Task Branch_search_caps_page_size_and_orders_ties_stably()
    {
        var connectionString = Environment.GetEnvironmentVariable(ConnectionVariable)!;
        AssertApprovedConnection(connectionString);
        var databaseOptions = new DatabaseOptions
        {
            Mode = "Multi",
            Provider = "PostgreSql",
            ConnectionString = connectionString,
            EnableRetryOnFailure = false,
        };
        var options = new DbContextOptionsBuilder<PostgreSqlOrganizationCoreDbContext>()
            .UseNpgsql(connectionString, provider =>
                provider.MigrationsAssembly(
                    typeof(PostgreSqlOrganizationCoreDbContext).Assembly.GetName().Name
                )
            )
            .Options;

        await using var context = new PostgreSqlOrganizationCoreDbContext(options, databaseOptions);
        await context.Database.MigrateAsync();
        await using var transaction = await context.Database.BeginTransactionAsync();

        var legalEntity = new LegalEntity
        {
            Id = Guid.NewGuid(),
            Name = "PostgreSQL Pagination Acceptance",
            Country = "EG",
        };
        var businessUnit = new BusinessUnit
        {
            Id = Guid.NewGuid(),
            Name = "PostgreSQL Pagination Acceptance",
            LegalEntityId = legalEntity.Id,
            LegalEntityNavigation = legalEntity,
        };
        var searchTerm = $"page-{Guid.NewGuid():N}";
        var branches = Enumerable
            .Range(0, 101)
            .Select(index => new Branch
            {
                Id = Guid.NewGuid(),
                Name = $"{searchTerm} branch {index:D3}",
                BusinessUnitId = businessUnit.Id,
                BusinessUnitNavigation = businessUnit,
                TimeZone = "Africa/Cairo",
            })
            .ToArray();

        context.Add(legalEntity);
        context.Add(businessUnit);
        context.AddRange(branches);
        await context.SaveChangesAsync();

        var tiedTimestamp = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var branchIds = branches.Select(branch => branch.Id).ToArray();
        await context
            .Branches.Where(branch => branchIds.Contains(branch.Id))
            .ExecuteUpdateAsync(update =>
                update.SetProperty(branch => branch.CreatedAt, tiedTimestamp)
            );

        var repository = new BranchRepository(context);
        var (firstPage, totalCount) = await repository.GetPagedAsync(1, 1000, searchTerm);
        var (secondPage, secondPageCount) = await repository.GetPagedAsync(2, 1000, searchTerm);
        var expectedIds = branches.Select(branch => branch.Id).Order().ToArray();

        Assert.Equal(101, totalCount);
        Assert.Equal(totalCount, secondPageCount);
        Assert.Equal(100, firstPage.Count);
        Assert.Single(secondPage);
        Assert.Equal(expectedIds.Take(100), firstPage.Select(branch => branch.Id));
        Assert.Equal(expectedIds.Skip(100), secondPage.Select(branch => branch.Id));

        await transaction.RollbackAsync();
    }

    [OrganizationCorePostgreSqlFact]
    public async Task Lookup_scope_filters_platform_rows_before_count_and_pagination()
    {
        var connectionString = Environment.GetEnvironmentVariable(ConnectionVariable)!;
        AssertApprovedConnection(connectionString);
        var databaseOptions = new DatabaseOptions
        {
            Mode = "Multi",
            Provider = "PostgreSql",
            ConnectionString = connectionString,
            EnableRetryOnFailure = false,
        };
        var options = new DbContextOptionsBuilder<PostgreSqlOrganizationCoreDbContext>()
            .UseNpgsql(connectionString, provider =>
                provider.MigrationsAssembly(
                    typeof(PostgreSqlOrganizationCoreDbContext).Assembly.GetName().Name
                )
            )
            .Options;

        var tenantId = Guid.NewGuid();
        await using var context = new PostgreSqlOrganizationCoreDbContext(
            options,
            databaseOptions,
            FakeCurrentUser.Authenticated().ForTenant(tenantId)
        );
        await context.Database.MigrateAsync();
        await using var transaction = await context.Database.BeginTransactionAsync();

        var legalEntity = new LegalEntity
        {
            Id = Guid.NewGuid(),
            Name = "Lookup Scope Acceptance",
            Country = "EG",
        };
        var businessUnit = new BusinessUnit
        {
            Id = Guid.NewGuid(),
            Name = "Lookup Scope Acceptance",
            LegalEntityId = legalEntity.Id,
            LegalEntityNavigation = legalEntity,
        };
        var search = $"scope-{Guid.NewGuid():N}";
        var tenantBranch = new Branch
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Name = $"{search} tenant",
            BusinessUnitId = businessUnit.Id,
            BusinessUnitNavigation = businessUnit,
        };
        var platformBranch = new Branch
        {
            Id = Guid.NewGuid(),
            TenantId = null,
            Name = $"{search} platform",
            BusinessUnitId = businessUnit.Id,
            BusinessUnitNavigation = businessUnit,
        };

        context.AddRange(legalEntity, businessUnit, tenantBranch, platformBranch);
        await context.SaveChangesAsync();

        var (items, totalCount) = await new BranchRepository(context).GetLookupPagedAsync(
            1,
            20,
            search,
            [tenantId],
            includePlatformRows: false
        );

        Assert.Equal(1, totalCount);
        var item = Assert.Single(items);
        Assert.Equal(tenantBranch.Id, item.Id);
        await transaction.RollbackAsync();
    }

    [OrganizationCorePostgreSqlFact]
    public async Task Fuzzy_lookup_tolerates_one_typo_and_scopes_before_candidate_ranking_and_count()
    {
        var connectionString = Environment.GetEnvironmentVariable(ConnectionVariable)!;
        AssertApprovedConnection(connectionString);
        var databaseOptions = new DatabaseOptions
        {
            Mode = "Multi",
            Provider = "PostgreSql",
            ConnectionString = connectionString,
            EnableRetryOnFailure = false,
        };
        var options = new DbContextOptionsBuilder<PostgreSqlOrganizationCoreDbContext>()
            .UseNpgsql(connectionString, provider =>
                provider.MigrationsAssembly(
                    typeof(PostgreSqlOrganizationCoreDbContext).Assembly.GetName().Name
                )
            )
            .Options;
        var tenantId = Guid.NewGuid();
        await using var context = new PostgreSqlOrganizationCoreDbContext(
            options,
            databaseOptions,
            FakeCurrentUser.Authenticated().ForTenant(tenantId)
        );
        await context.Database.MigrateAsync();
        await using var transaction = await context.Database.BeginTransactionAsync();

        var legalEntity = new LegalEntity
        {
            Id = Guid.NewGuid(),
            Name = "Fuzzy Lookup Acceptance",
            Country = "EG",
        };
        var businessUnit = new BusinessUnit
        {
            Id = Guid.NewGuid(),
            Name = "Fuzzy Lookup Acceptance",
            LegalEntityId = legalEntity.Id,
            LegalEntityNavigation = legalEntity,
        };

        Branch CreateBranch(string name, Guid? rowTenantId)
        {
            Assert.True(MultilingualSearchNormalizer.TryNormalize(name, out var normalized));
            return new Branch
            {
                Id = Guid.NewGuid(),
                TenantId = rowTenantId,
                Name = name,
                NormalizedSearchName = normalized.Value,
                SearchProfileVersion = normalized.ProfileVersion,
                BusinessUnitId = businessUnit.Id,
                BusinessUnitNavigation = businessUnit,
                TimeZone = "Africa/Cairo",
            };
        }

        var authorized = CreateBranch("Cairo Sports Branch", tenantId);
        var candidateWithInsufficientSimilarity = CreateBranch("Cairship Sports Branch", tenantId);
        var shortTokenTypoCandidate = CreateBranch("abxd", tenantId);
        var exactRankedCandidate = CreateBranch("Cairo Sports", tenantId);
        var tokenRankedCandidate = CreateBranch("Sports Cairo Center", tenantId);
        var fuzzyRankedCandidate = CreateBranch("Cairp Sports", tenantId);
        var arabicConfusableCandidate = CreateBranch("فرع القاهرة", tenantId);
        var childTenantId = Guid.NewGuid();
        var sameNameFromAnotherTenant = CreateBranch("Cairo Sports Branch", Guid.NewGuid());
        var childTenantBranch = CreateBranch("Cairo Sports Branch", childTenantId);
        var platform = CreateBranch("Cairo Platform Branch", null);
        var department = new Department
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Code = "DEPT-SEARCH-ACC",
            Name = "Search Acceptance Department",
            NameEn = "Search Acceptance Department",
            NameAr = "قسم القبول للبحث",
            BranchId = authorized.Id,
            BranchNavigation = authorized,
        };
        var restrictedTeam = new Team
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Name = "Restricted Search Acceptance Team",
            DepartmentId = department.Id,
            DepartmentNavigation = department,
            IsActive = true,
        };
        var childDepartment = new Department
        {
            Id = Guid.NewGuid(),
            TenantId = childTenantId,
            Code = "DEPT-CHILD-ACC",
            Name = "Child Hierarchy Acceptance Department",
            NameEn = "Child Hierarchy Acceptance Department",
            NameAr = "القسم الفرعي للقبول",
            BranchId = childTenantBranch.Id,
            BranchNavigation = childTenantBranch,
        };
        var childTenantTeam = new Team
        {
            Id = Guid.NewGuid(),
            TenantId = childTenantId,
            Name = "Child Hierarchy Acceptance Team",
            DepartmentId = childDepartment.Id,
            DepartmentNavigation = childDepartment,
            IsActive = true,
        };
        context.AddRange(
            legalEntity,
            businessUnit,
            authorized,
            candidateWithInsufficientSimilarity,
            shortTokenTypoCandidate,
            exactRankedCandidate,
            tokenRankedCandidate,
            fuzzyRankedCandidate,
            arabicConfusableCandidate,
            sameNameFromAnotherTenant,
            childTenantBranch,
            department,
            restrictedTeam,
            childDepartment,
            childTenantTeam,
            platform
        );
        await context.SaveChangesAsync();

        var entityTypes = new EntityTypeRegistry();
        entityTypes.Register(
            OrganizationBranchLookupProvider.BranchKey,
            "OrganizationCore",
            "Branch",
            "الفرع",
            "branches"
        );
        entityTypes.Register(
            OrganizationTeamLookupProvider.TeamKey,
            "OrganizationCore",
            "Team",
            "الفريق",
            "teams"
        );
        var currentUser = FakeCurrentUser
            .Authenticated()
            .ForTenant(tenantId)
            .WithPermissions("branches.view", "teams.view");
        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        scopeResolver
            .HasTenantWideScopeAsync(
                tenantId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        scopeResolver
            .CanAccessBranchAsync(
                tenantId,
                authorized.Id,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        var provider = new OrganizationBranchLookupProvider(
            new BranchRepository(context),
            new RestrictedFieldsResolver(currentUser),
            currentUser,
            scopeResolver
        );
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetEffectiveScopeAsync("branches.view", Arg.Any<CancellationToken>())
            .Returns(DataScope.OwnTenant);
        dataScope
            .GetAccessibleTenantIdsAsync("branches.view", Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)new[] { tenantId });
        dataScope
            .GetEffectiveScopeAsync("teams.view", Arg.Any<CancellationToken>())
            .Returns(DataScope.OwnTenant);
        dataScope
            .GetAccessibleTenantIdsAsync("teams.view", Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)new[] { tenantId });
        var registry = new EntityLookupRegistry(
            [provider],
            entityTypes,
            currentUser,
            dataScope,
            NullLogger<EntityLookupRegistry>.Instance
        );

        var registryResult = await registry.SearchAsync(
            new EntityLookupRequest(
                OrganizationBranchLookupProvider.BranchKey,
                "cairp branch",
                1,
                20
            ),
            CancellationToken.None
        );
        Assert.True(registryResult.IsSuccess);
        var items = registryResult.Value.Items;
        var totalCount = registryResult.Value.TotalCount;

        Assert.Equal(1, totalCount);
        var item = Assert.Single(items);
        Assert.Equal(authorized.Id, item.Id);
        Assert.Equal("Cairo Sports Branch", item.DisplayName);
        Assert.Equal("Africa/Cairo", item.Secondary);
        var protectedArabicPair = await registry.SearchAsync(
            new EntityLookupRequest(
                OrganizationBranchLookupProvider.BranchKey,
                "فرع القاهره",
                1,
                20
            ),
            CancellationToken.None
        );
        Assert.True(protectedArabicPair.IsSuccess);
        Assert.Empty(protectedArabicPair.Value.Items);
        Assert.Equal(0, protectedArabicPair.Value.TotalCount);

        var authorizedResolve = await registry.ResolveAsync(
            OrganizationBranchLookupProvider.BranchKey,
            authorized.Id,
            CancellationToken.None
        );
        var foreignTenantResolve = await registry.ResolveAsync(
            OrganizationBranchLookupProvider.BranchKey,
            sameNameFromAnotherTenant.Id,
            CancellationToken.None
        );
        var platformResolve = await registry.ResolveAsync(
            OrganizationBranchLookupProvider.BranchKey,
            platform.Id,
            CancellationToken.None
        );
        var missingResolve = await registry.ResolveAsync(
            OrganizationBranchLookupProvider.BranchKey,
            Guid.NewGuid(),
            CancellationToken.None
        );
        Assert.True(authorizedResolve.IsSuccess);
        Assert.False(foreignTenantResolve.IsSuccess);
        Assert.False(platformResolve.IsSuccess);
        Assert.False(missingResolve.IsSuccess);
        Assert.Equal(ErrorCodes.NotFound, foreignTenantResolve.Error.Code);
        Assert.Equal(foreignTenantResolve.Error.Code, platformResolve.Error.Code);
        Assert.Equal(foreignTenantResolve.Error.Code, missingResolve.Error.Code);
        Assert.Equal(foreignTenantResolve.Error.Message, platformResolve.Error.Message);
        Assert.Equal(foreignTenantResolve.Error.Message, missingResolve.Error.Message);

        var rankedItems = await SearchThroughRegistryAsync("cairo sports");
        Assert.Equal(
            new[]
            {
                exactRankedCandidate.Id,
                authorized.Id,
                tokenRankedCandidate.Id,
                fuzzyRankedCandidate.Id,
            },
            rankedItems.Select(item => item.Id)
        );

        var restrictedUser = FakeCurrentUser
            .Authenticated()
            .ForTenant(tenantId)
            .WithPermissions("branches.view", "teams.view")
            .WithRestrictedFields("branches", nameof(Branch.Name))
            .WithRestrictedFields("teams", nameof(Team.Name));
        var restrictedProvider = new OrganizationBranchLookupProvider(
            new BranchRepository(context),
            new RestrictedFieldsResolver(restrictedUser),
            restrictedUser,
            scopeResolver
        );
        var restrictedRegistry = new EntityLookupRegistry(
            [
                restrictedProvider,
                new OrganizationTeamLookupProvider(
                    new TeamRepository(context),
                    new RestrictedFieldsResolver(restrictedUser),
                    restrictedUser,
                    scopeResolver,
                    new DepartmentRepository(context)
                ),
            ],
            entityTypes,
            restrictedUser,
            dataScope,
            NullLogger<EntityLookupRegistry>.Instance
        );
        var restrictedSearch = await restrictedRegistry.SearchAsync(
            new EntityLookupRequest(
                OrganizationBranchLookupProvider.BranchKey,
                "cairo sports",
                1,
                20
            ),
            CancellationToken.None
        );
        Assert.True(restrictedSearch.IsSuccess);
        Assert.Empty(restrictedSearch.Value.Items);
        Assert.Equal(0, restrictedSearch.Value.TotalCount);
        var restrictedResolve = await restrictedRegistry.ResolveAsync(
            OrganizationBranchLookupProvider.BranchKey,
            authorized.Id,
            CancellationToken.None
        );
        var restrictedMissingResolve = await restrictedRegistry.ResolveAsync(
            OrganizationBranchLookupProvider.BranchKey,
            Guid.NewGuid(),
            CancellationToken.None
        );
        Assert.False(restrictedResolve.IsSuccess);
        Assert.False(restrictedMissingResolve.IsSuccess);
        Assert.Equal(ErrorCodes.NotFound, restrictedResolve.Error.Code);
        Assert.Equal(restrictedMissingResolve.Error.Code, restrictedResolve.Error.Code);
        Assert.Equal(restrictedMissingResolve.Error.Message, restrictedResolve.Error.Message);

        var restrictedTeamSearch = await restrictedRegistry.SearchAsync(
            new EntityLookupRequest(OrganizationTeamLookupProvider.TeamKey, "restricted", 1, 20),
            CancellationToken.None
        );
        Assert.True(restrictedTeamSearch.IsSuccess);
        Assert.Empty(restrictedTeamSearch.Value.Items);
        Assert.Equal(0, restrictedTeamSearch.Value.TotalCount);
        var restrictedTeamResolve = await restrictedRegistry.ResolveAsync(
            OrganizationTeamLookupProvider.TeamKey,
            restrictedTeam.Id,
            CancellationToken.None
        );
        var missingTeamResolve = await restrictedRegistry.ResolveAsync(
            OrganizationTeamLookupProvider.TeamKey,
            Guid.NewGuid(),
            CancellationToken.None
        );
        Assert.False(restrictedTeamResolve.IsSuccess);
        Assert.False(missingTeamResolve.IsSuccess);
        Assert.Equal(missingTeamResolve.Error.Code, restrictedTeamResolve.Error.Code);
        Assert.Equal(missingTeamResolve.Error.Message, restrictedTeamResolve.Error.Message);

        currentUser.WithHierarchyPath($"/{tenantId}/").IncludingChildTenants();
        scopeResolver
            .HasTenantWideScopeAsync(
                childTenantId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        scopeResolver
            .CanAccessBranchAsync(
                childTenantId,
                childTenantBranch.Id,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        dataScope
            .GetEffectiveScopeAsync("branches.view", Arg.Any<CancellationToken>())
            .Returns(DataScope.Hierarchy);
        dataScope
            .GetAccessibleTenantIdsAsync("branches.view", Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)new[] { tenantId, childTenantId });
        var hierarchySearch = await registry.SearchAsync(
            new EntityLookupRequest(
                OrganizationBranchLookupProvider.BranchKey,
                "cairp branch",
                1,
                20
            ),
            CancellationToken.None
        );
        Assert.True(hierarchySearch.IsSuccess);
        Assert.Equal(2, hierarchySearch.Value.TotalCount);
        Assert.Equal(
            new[] { authorized.Id, childTenantBranch.Id }.OrderBy(id => id),
            hierarchySearch.Value.Items.Select(item => item.Id).OrderBy(id => id)
        );
        var childResolve = await registry.ResolveAsync(
            OrganizationBranchLookupProvider.BranchKey,
            childTenantBranch.Id,
            CancellationToken.None
        );
        Assert.True(childResolve.IsSuccess);

        dataScope
            .GetEffectiveScopeAsync("teams.view", Arg.Any<CancellationToken>())
            .Returns(DataScope.OwnTenant);
        dataScope
            .GetAccessibleTenantIdsAsync("teams.view", Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)new[] { tenantId });
        var teamRegistry = new EntityLookupRegistry(
            [
                new OrganizationTeamLookupProvider(
                    new TeamRepository(context),
                    new RestrictedFieldsResolver(currentUser),
                    currentUser,
                    scopeResolver,
                    new DepartmentRepository(context)
                ),
            ],
            entityTypes,
            currentUser,
            dataScope,
            NullLogger<EntityLookupRegistry>.Instance
        );
        var ownTeamSearch = await teamRegistry.SearchAsync(
            new EntityLookupRequest(
                OrganizationTeamLookupProvider.TeamKey,
                "child hierarchy",
                1,
                20
            ),
            CancellationToken.None
        );
        Assert.True(ownTeamSearch.IsSuccess);
        Assert.Equal(0, ownTeamSearch.Value.TotalCount);

        dataScope
            .GetEffectiveScopeAsync("teams.view", Arg.Any<CancellationToken>())
            .Returns(DataScope.Hierarchy);
        dataScope
            .GetAccessibleTenantIdsAsync("teams.view", Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)new[] { tenantId, childTenantId });
        var hierarchyTeamSearch = await teamRegistry.SearchAsync(
            new EntityLookupRequest(
                OrganizationTeamLookupProvider.TeamKey,
                "child hierarchy",
                1,
                20
            ),
            CancellationToken.None
        );
        Assert.True(hierarchyTeamSearch.IsSuccess);
        Assert.Equal(1, hierarchyTeamSearch.Value.TotalCount);
        Assert.Collection(hierarchyTeamSearch.Value.Items, item =>
            Assert.Equal(childTenantTeam.Id, item.Id)
        );
        var childTeamResolve = await teamRegistry.ResolveAsync(
            OrganizationTeamLookupProvider.TeamKey,
            childTenantTeam.Id,
            CancellationToken.None
        );
        Assert.True(childTeamResolve.IsSuccess);

        currentUser.WithHierarchyPath(null);
        dataScope
            .GetEffectiveScopeAsync("branches.view", Arg.Any<CancellationToken>())
            .Returns(DataScope.OwnTenant);
        dataScope
            .GetAccessibleTenantIdsAsync("branches.view", Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)new[] { tenantId });
        dataScope
            .GetEffectiveScopeAsync("teams.view", Arg.Any<CancellationToken>())
            .Returns(DataScope.OwnTenant);
        dataScope
            .GetAccessibleTenantIdsAsync("teams.view", Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)new[] { tenantId });

        var (shortTokenItems, shortTokenCount) = await SearchAsync("abcd", 10);
        Assert.Equal(1, shortTokenCount);
        var shortTokenItem = Assert.Single(shortTokenItems);
        Assert.Equal(shortTokenTypoCandidate.Id, shortTokenItem.Item.Id);
        authorized.Name = "London Sports Branch";
        await context.SaveChangesAsync();
        var (renamedItems, renamedCount) = await SearchAsync("londan");
        Assert.Equal(1, renamedCount);
        var renamedItem = Assert.Single(renamedItems);
        Assert.Equal(authorized.Id, renamedItem.Item.Id);
        authorized.IsDeleted = true;
        await context.SaveChangesAsync();
        var (deletedItems, deletedCount) = await SearchAsync("londan");
        Assert.Equal(0, deletedCount);
        Assert.Empty(deletedItems);
        await transaction.RollbackAsync();

        async Task<(IReadOnlyList<EntityLookupRow> Items, int TotalCount)> SearchAsync(
            string search,
            int pageSize = 20
        )
        {
            var result = await provider.SearchAsync(
                new EntityLookupRequest(
                    OrganizationBranchLookupProvider.BranchKey,
                    search,
                    1,
                    pageSize
                ),
                EntityLookupScope.ForTenants([tenantId]),
                CancellationToken.None
            );
            return (result.Items, result.TotalCount);
        }

        async Task<IReadOnlyList<EntityLookupItem>> SearchThroughRegistryAsync(string search)
        {
            var result = await registry.SearchAsync(
                new EntityLookupRequest(OrganizationBranchLookupProvider.BranchKey, search, 1, 20),
                CancellationToken.None
            );
            Assert.True(result.IsSuccess);
            return result.Value.Items;
        }
    }

    [OrganizationCorePostgreSqlFact]
    public async Task Fuzzy_lookup_flags_a_truncated_authorized_candidate_window()
    {
        var connectionString = Environment.GetEnvironmentVariable(ConnectionVariable)!;
        AssertApprovedConnection(connectionString);
        var tenantId = Guid.NewGuid();
        var databaseOptions = new DatabaseOptions
        {
            Mode = "Multi",
            Provider = "PostgreSql",
            ConnectionString = connectionString,
            EnableRetryOnFailure = false,
        };
        var options = new DbContextOptionsBuilder<PostgreSqlOrganizationCoreDbContext>()
            .UseNpgsql(connectionString, provider =>
                provider.MigrationsAssembly(
                    typeof(PostgreSqlOrganizationCoreDbContext).Assembly.GetName().Name
                )
            )
            .Options;

        await using var context = new PostgreSqlOrganizationCoreDbContext(
            options,
            databaseOptions,
            FakeCurrentUser.Authenticated().ForTenant(tenantId)
        );
        await context.Database.MigrateAsync();
        await using var transaction = await context.Database.BeginTransactionAsync();

        var legalEntity = new LegalEntity
        {
            Id = Guid.NewGuid(),
            Name = "Bounded Search Acceptance",
            Country = "EG",
        };
        var businessUnit = new BusinessUnit
        {
            Id = Guid.NewGuid(),
            Name = "Bounded Search Acceptance",
            LegalEntityId = legalEntity.Id,
            LegalEntityNavigation = legalEntity,
        };
        var branches = Enumerable
            .Range(0, 501)
            .Select(index => new Branch
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                Name = $"Cairo Arena {index:D3}",
                BusinessUnitId = businessUnit.Id,
                BusinessUnitNavigation = businessUnit,
                TimeZone = "Africa/Cairo",
            })
            .ToArray();
        context.AddRange(legalEntity, businessUnit);
        context.Branches.AddRange(branches);
        await context.SaveChangesAsync();

        var repository = new BranchRepository(context);
        var firstPage = await repository.GetFuzzyLookupPagedAsync(
            1,
            20,
            "Cairo Arena",
            [tenantId],
            includePlatformRows: false,
            CancellationToken.None
        );
        var lastAvailablePage = await repository.GetFuzzyLookupPagedAsync(
            25,
            20,
            "Cairo Arena",
            [tenantId],
            includePlatformRows: false,
            CancellationToken.None
        );
        var beyondCandidateWindow = await repository.GetFuzzyLookupPagedAsync(
            26,
            20,
            "Cairo Arena",
            [tenantId],
            includePlatformRows: false,
            CancellationToken.None
        );

        Assert.Equal(500, firstPage.TotalCount);
        Assert.Equal(20, firstPage.Items.Count);
        Assert.True(firstPage.MayHaveMoreResults);
        Assert.Equal(500, lastAvailablePage.TotalCount);
        Assert.Equal(20, lastAvailablePage.Items.Count);
        Assert.True(lastAvailablePage.MayHaveMoreResults);
        Assert.Empty(beyondCandidateWindow.Items);
        Assert.Equal(500, beyondCandidateWindow.TotalCount);
        Assert.True(beyondCandidateWindow.MayHaveMoreResults);

        // Model a profile migration before the operator backfill has rebuilt terms. The bounded
        // fallback path must detect its own extra row rather than silently returning an apparently
        // complete count.
        var branchIds = branches.Select(branch => branch.Id).ToArray();
        await context
            .BranchSearchTerms.Where(term => branchIds.Contains(term.BranchId))
            .ExecuteDeleteAsync();
        await context
            .Branches.Where(branch => branchIds.Contains(branch.Id))
            .ExecuteUpdateAsync(update =>
                update.SetProperty(
                    branch => EF.Property<int?>(branch, "CandidateIndexVersion"),
                    (int?)null
                )
            );

        var pendingIndexWindow = await repository.GetFuzzyLookupPagedAsync(
            1,
            20,
            "Cairo Arena",
            [tenantId],
            includePlatformRows: false,
            CancellationToken.None
        );
        Assert.Equal(500, pendingIndexWindow.TotalCount);
        Assert.Equal(20, pendingIndexWindow.Items.Count);
        Assert.True(pendingIndexWindow.MayHaveMoreResults);
        _output.WriteLine("orgcore_fuzzy_candidate_window=500, may_have_more_results=true");
        _output.WriteLine("orgcore_pending_index_candidate_window=500, may_have_more_results=true");

        await transaction.RollbackAsync();
    }

    [OrganizationCorePostgreSqlFact]
    public async Task Fuzzy_candidate_query_uses_tenant_leading_postgresql_index()
    {
        var connectionString = Environment.GetEnvironmentVariable(ConnectionVariable)!;
        AssertApprovedConnection(connectionString);
        var tenantId = Guid.NewGuid();
        var databaseOptions = new DatabaseOptions
        {
            Mode = "Multi",
            Provider = "PostgreSql",
            ConnectionString = connectionString,
            EnableRetryOnFailure = false,
        };
        var interceptor = new CapturingCandidateQueryInterceptor();
        var options = new DbContextOptionsBuilder<PostgreSqlOrganizationCoreDbContext>()
            .UseNpgsql(connectionString, provider =>
                provider.MigrationsAssembly(
                    typeof(PostgreSqlOrganizationCoreDbContext).Assembly.GetName().Name
                )
            )
            .AddInterceptors(interceptor)
            .Options;

        await using var context = new PostgreSqlOrganizationCoreDbContext(
            options,
            databaseOptions,
            FakeCurrentUser.Authenticated().ForTenant(tenantId)
        );
        await context.Database.MigrateAsync();
        await using var transaction = await context.Database.BeginTransactionAsync();

        var suffix = Guid.NewGuid().ToString("N");
        var legalEntity = new LegalEntity
        {
            Id = Guid.NewGuid(),
            Name = "Search Plan Acceptance",
            Country = "EG",
        };
        var businessUnit = new BusinessUnit
        {
            Id = Guid.NewGuid(),
            Name = "Search Plan Acceptance",
            LegalEntityId = legalEntity.Id,
            LegalEntityNavigation = legalEntity,
        };
        var target = new Branch
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Name = $"Cairo Arena {suffix}",
            BusinessUnitId = businessUnit.Id,
            BusinessUnitNavigation = businessUnit,
            TimeZone = "Africa/Cairo",
        };
        var distractors = Enumerable
            .Range(0, 5_000)
            .Select(index => new Branch
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                Name = $"Training Facility {index:D4}",
                BusinessUnitId = businessUnit.Id,
                BusinessUnitNavigation = businessUnit,
                TimeZone = "Africa/Cairo",
            })
            .ToArray();
        context.AddRange(legalEntity, businessUnit, target);
        context.Branches.AddRange(distractors);
        await context.SaveChangesAsync();
        await context.Database.ExecuteSqlRawAsync("ANALYZE");

        interceptor.Reset();
        var repository = new BranchRepository(context);
        var searchDuration = Stopwatch.StartNew();
        var search = await repository.GetFuzzyLookupPagedAsync(
            page: 1,
            pageSize: 20,
            search: $"Cairo Arena {suffix}",
            tenantIds: [tenantId],
            includePlatformRows: false,
            ct: CancellationToken.None
        );
        searchDuration.Stop();

        Assert.Equal(1, search.TotalCount);
        Assert.Equal(target.Id, Assert.Single(search.Items).Id);
        var captured = Assert.IsType<CapturedCandidateQuery>(interceptor.CapturedQuery);
        var connection = (NpgsqlConnection)context.Database.GetDbConnection();
        await using var explain = new NpgsqlCommand(
            $"EXPLAIN (ANALYZE, BUFFERS, FORMAT TEXT) {captured.CommandText}",
            connection,
            (NpgsqlTransaction)context.Database.CurrentTransaction!.GetDbTransaction()
        );
        foreach (var parameter in captured.Parameters)
        {
            explain.Parameters.Add(
                new NpgsqlParameter(parameter.Name, parameter.Type)
                {
                    Value = parameter.Value ?? DBNull.Value,
                }
            );
        }
        var planLines = new List<string>();
        await using (var reader = await explain.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                planLines.Add(reader.GetString(0));
            }
        }

        var plan = string.Join(Environment.NewLine, planLines);
        var indexName = "IX_BranchSearchTerms_tenant_id_profile_version_term_branch_id";
        Assert.True(
            plan.Contains(indexName, StringComparison.Ordinal),
            $"The fuzzy candidate query did not use its tenant-leading index. Actual PostgreSQL plan:{Environment.NewLine}{plan}"
        );
        _output.WriteLine($"synthetic_distractor_branches={distractors.Length + 1}");
        _output.WriteLine(
            $"fuzzy_repository_elapsed_ms={searchDuration.Elapsed.TotalMilliseconds:F3}"
        );
        _output.WriteLine(
            planLines.First(line => line.Contains(indexName, StringComparison.Ordinal))
        );
        _output.WriteLine(
            planLines.Last(line => line.StartsWith("Execution Time:", StringComparison.Ordinal))
        );

        var fallbackCaptured = Assert.IsType<CapturedCandidateQuery>(
            interceptor.CapturedFallbackQuery
        );
        await using var fallbackExplain = new NpgsqlCommand(
            $"EXPLAIN (ANALYZE, BUFFERS, FORMAT TEXT) {fallbackCaptured.CommandText}",
            connection,
            (NpgsqlTransaction)context.Database.CurrentTransaction!.GetDbTransaction()
        );
        foreach (var parameter in fallbackCaptured.Parameters)
        {
            fallbackExplain.Parameters.Add(
                new NpgsqlParameter(parameter.Name, parameter.Type)
                {
                    Value = parameter.Value ?? DBNull.Value,
                }
            );
        }
        var fallbackPlanLines = new List<string>();
        await using (var reader = await fallbackExplain.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                fallbackPlanLines.Add(reader.GetString(0));
            }
        }

        var fallbackPlan = string.Join(Environment.NewLine, fallbackPlanLines);
        var pendingIndexName = "IX_branches_tenant_id_candidate_index_version";
        Assert.True(
            fallbackPlan.Contains(pendingIndexName, StringComparison.Ordinal),
            $"The legacy fallback did not seek unindexed tenant candidates through its index:{Environment.NewLine}{fallbackPlan}"
        );
        Assert.Contains(fallbackPlanLines, line =>
            line.Contains("Index Cond:", StringComparison.Ordinal)
            && line.Contains("candidate_index_version", StringComparison.Ordinal)
        );
        _output.WriteLine("legacy_fallback_plan_start");
        foreach (var line in fallbackPlanLines)
        {
            _output.WriteLine(line);
        }
        _output.WriteLine("legacy_fallback_plan_end");

        var fixtureBranchIds = distractors.Select(branch => branch.Id).Append(target.Id).ToArray();
        await context
            .BranchSearchTerms.Where(term => fixtureBranchIds.Contains(term.BranchId))
            .ExecuteDeleteAsync();
        await context
            .Branches.Where(branch => fixtureBranchIds.Contains(branch.Id))
            .ExecuteUpdateAsync(update =>
                update.SetProperty(
                    branch => EF.Property<int?>(branch, "CandidateIndexVersion"),
                    (int?)null
                )
            );
        Assert.Equal(
            0,
            await context
                .BranchSearchTerms.IgnoreQueryFilters()
                .CountAsync(term => fixtureBranchIds.Contains(term.BranchId))
        );
        var pendingTarget = await context
            .Branches.IgnoreQueryFilters()
            .Where(branch => branch.Id == target.Id)
            .Select(branch => new
            {
                branch.TenantId,
                branch.IsDeleted,
                branch.Name,
                branch.NormalizedSearchName,
                branch.SearchProfileVersion,
                CandidateIndexVersion = EF.Property<int?>(branch, "CandidateIndexVersion"),
            })
            .SingleAsync();
        Assert.Equal(tenantId, pendingTarget.TenantId);
        Assert.False(pendingTarget.IsDeleted);
        Assert.NotEmpty(pendingTarget.Name);
        Assert.Null(pendingTarget.CandidateIndexVersion);
        Assert.Equal(
            MultilingualSearchNormalizer.CurrentProfileVersion,
            pendingTarget.SearchProfileVersion
        );
        Assert.Contains("cairo", pendingTarget.NormalizedSearchName, StringComparison.Ordinal);
        Assert.Equal(
            1,
            await context
                .Branches.IgnoreQueryFilters()
                .Where(branch =>
                    branch.Id == target.Id
                    && !branch.IsDeleted
                    && branch.TenantId == tenantId
                    && branch.Name.Length > 0
                    && EF.Property<int?>(branch, "CandidateIndexVersion") == null
                    && branch.SearchProfileVersion
                        == MultilingualSearchNormalizer.CurrentProfileVersion
                    && branch.NormalizedSearchName != null
                    && branch.NormalizedSearchName.Contains("cai")
                )
                .CountAsync()
        );
        await context.Database.ExecuteSqlRawAsync("ANALYZE");

        interceptor.Reset();
        var pendingSearch = await repository.GetFuzzyLookupPagedAsync(
            page: 1,
            pageSize: 20,
            search: $"Cairo Arena {suffix}",
            tenantIds: [tenantId],
            includePlatformRows: false,
            ct: CancellationToken.None
        );

        var pendingFallback = Assert.IsType<CapturedCandidateQuery>(
            interceptor.CapturedFallbackQuery
        );
        await using var pendingExplain = new NpgsqlCommand(
            $"EXPLAIN (ANALYZE, BUFFERS, FORMAT TEXT) {pendingFallback.CommandText}",
            connection,
            (NpgsqlTransaction)context.Database.CurrentTransaction!.GetDbTransaction()
        );
        foreach (var parameter in pendingFallback.Parameters)
        {
            pendingExplain.Parameters.Add(
                new NpgsqlParameter(parameter.Name, parameter.Type)
                {
                    Value = parameter.Value ?? DBNull.Value,
                }
            );
        }
        var pendingPlanLines = new List<string>();
        await using (var reader = await pendingExplain.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                pendingPlanLines.Add(reader.GetString(0));
            }
        }

        _output.WriteLine($"pending_search_total={pendingSearch.TotalCount}");
        _output.WriteLine($"pending_fallback_parameter_count={pendingFallback.Parameters.Count}");
        foreach (
            var line in pendingPlanLines.Where(line =>
                line.Contains("Scan", StringComparison.Ordinal)
                || line.Contains("actual rows=", StringComparison.Ordinal)
                || line.Contains("Rows Removed by Filter:", StringComparison.Ordinal)
                || line.StartsWith("Execution Time:", StringComparison.Ordinal)
            )
        )
        {
            _output.WriteLine(line);
        }
        Assert.Equal(1, pendingSearch.TotalCount);
        Assert.Equal(target.Id, Assert.Single(pendingSearch.Items).Id);

        _output.WriteLine("pending_backfill_plan_start");
        foreach (var line in pendingPlanLines)
        {
            _output.WriteLine(line);
        }
        _output.WriteLine("pending_backfill_plan_end");
        await transaction.RollbackAsync();
    }

    private static void AssertApprovedConnection(string connectionString)
    {
        var parsed = new NpgsqlConnectionStringBuilder(connectionString);
        var configuredHost = parsed.Host;
        var isLoopback =
            string.Equals(configuredHost, "localhost", StringComparison.OrdinalIgnoreCase)
            || configuredHost is not null
                && IPAddress.TryParse(configuredHost, out var address)
                && IPAddress.IsLoopback(address);
        var approvedDevelopmentHost = Environment.GetEnvironmentVariable(
            ApprovedDevelopmentHostVariable
        );
        var isExplicitlyApprovedDevelopmentHost =
            !string.IsNullOrWhiteSpace(approvedDevelopmentHost)
            && string.Equals(
                configuredHost,
                approvedDevelopmentHost,
                StringComparison.OrdinalIgnoreCase
            );
        Assert.True(
            isLoopback || isExplicitlyApprovedDevelopmentHost,
            $"PostgreSQL host must be loopback or explicitly allowlisted through {ApprovedDevelopmentHostVariable}."
        );
        Assert.Equal(ApprovedDatabase, parsed.Database);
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
            var targetIsBeingAdded =
                eventData
                    .Context?.ChangeTracker.Entries<LegalEntity>()
                    .Any(entry =>
                        entry.Entity.Id == legalEntityId && entry.State == EntityState.Added
                    ) == true;
            if (targetIsBeingAdded && Interlocked.Exchange(ref _failed, 1) == 0)
                throw new InvalidOperationException(
                    "Synthetic OrganizationCore pre-write failure."
                );

            return ValueTask.FromResult(result);
        }
    }

    private sealed class CapturingCandidateQueryInterceptor : DbCommandInterceptor
    {
        public CapturedCandidateQuery? CapturedQuery { get; private set; }
        public CapturedCandidateQuery? CapturedFallbackQuery { get; private set; }

        public void Reset()
        {
            CapturedQuery = null;
            CapturedFallbackQuery = null;
        }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default
        )
        {
            if (
                command.CommandText.Contains(
                    "BranchSearchTerms",
                    StringComparison.OrdinalIgnoreCase
                )
                || command.CommandText.Contains(
                    "candidate_index_version",
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                var parameters = command
                    .Parameters.Cast<NpgsqlParameter>()
                    .Select(parameter => new CapturedCandidateParameter(
                        parameter.ParameterName,
                        parameter.Value is Array array ? array.Clone() : parameter.Value,
                        parameter.NpgsqlDbType
                    ))
                    .ToArray();
                var captured = new CapturedCandidateQuery(command.CommandText, parameters);
                var capturesPendingIndexQuery =
                    command.CommandText.Contains(
                        "candidate_index_version",
                        StringComparison.OrdinalIgnoreCase
                    ) && command.CommandText.Contains("LIMIT", StringComparison.OrdinalIgnoreCase);
                if (capturesPendingIndexQuery)
                {
                    CapturedFallbackQuery ??= captured;
                }
                else
                {
                    CapturedQuery ??= captured;
                }
            }

            return ValueTask.FromResult(result);
        }
    }

    private sealed record CapturedCandidateQuery(
        string CommandText,
        IReadOnlyList<CapturedCandidateParameter> Parameters
    );

    private sealed record CapturedCandidateParameter(string Name, object? Value, NpgsqlDbType Type);
}

public sealed class OrganizationCorePostgreSqlFactAttribute : FactAttribute
{
    public OrganizationCorePostgreSqlFactAttribute()
    {
        if (
            string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable(
                    OrganizationCorePostgreSqlAcceptanceTests.ConnectionVariable
                )
            )
        )
        {
            Skip =
                $"Set {OrganizationCorePostgreSqlAcceptanceTests.ConnectionVariable} to run against the approved isolated PostgreSQL database.";
        }
    }
}

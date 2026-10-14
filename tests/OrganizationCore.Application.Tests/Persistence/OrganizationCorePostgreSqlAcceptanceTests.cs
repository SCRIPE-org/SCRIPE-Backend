using Core.Infrastructure.Database;
using Core.Application.Search;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Infrastructure.Persistence;
using OrganizationCore.Infrastructure.Persistence.Repositories;
using TestCommon.Authorization;

namespace OrganizationCore.Application.Tests.Persistence;

public sealed class OrganizationCorePostgreSqlAcceptanceTests
{
    public const string ConnectionVariable = "SCRIPE_ORGCORE_POSTGRESQL_TEST";
    private const string ApprovedDatabase = "SCRIPE_SHARED_SF_ORGCORE_TEST";

    [OrganizationCorePostgreSqlFact]
    public async Task Branch_search_runs_against_postgresql_and_is_transactionally_isolated()
    {
        var connectionString = Environment.GetEnvironmentVariable(ConnectionVariable);
        Assert.False(string.IsNullOrWhiteSpace(connectionString), $"Set {ConnectionVariable} to the approved isolated test database.");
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
                provider.MigrationsAssembly(typeof(PostgreSqlOrganizationCoreDbContext).Assembly.GetName().Name))
            .Options;

        await using var context = new PostgreSqlOrganizationCoreDbContext(options, databaseOptions);
        await context.Database.MigrateAsync();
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
        Assert.False(await context.Branches.IgnoreQueryFilters().AnyAsync(branch => branch.Id == branchId));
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
        Assert.True(MultilingualSearchNormalizer.TryNormalize(
            "فرع احمدى قديم", out var legacyNormalized,
            MultilingualSearchNormalizer.LegacyProfileVersion));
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

        context.AddRange(legalEntity, businessUnit, branch, legacyBranch);
        await context.SaveChangesAsync();

        await context.BranchSearchTerms.IgnoreQueryFilters()
            .Where(term => term.BranchId == branchId)
            .ExecuteDeleteAsync();
        await context.Branches.IgnoreQueryFilters()
            .Where(candidate => candidate.Id == branchId)
            .ExecuteUpdateAsync(update => update
                .SetProperty(candidate => candidate.NormalizedSearchName, (string?)null)
                .SetProperty(candidate => candidate.SearchProfileVersion, (int?)null));
        await context.BranchSearchTerms.IgnoreQueryFilters()
            .Where(term => term.BranchId == legacyBranch.Id)
            .ExecuteDeleteAsync();
        await context.Branches.IgnoreQueryFilters()
            .Where(candidate => candidate.Id == legacyBranch.Id)
            .ExecuteUpdateAsync(update => update
                .SetProperty(candidate => candidate.NormalizedSearchName, legacyNormalized.Value)
                .SetProperty(candidate => candidate.SearchProfileVersion, legacyNormalized.ProfileVersion));

        var repository = new BranchRepository(context);
        Assert.Equal(1, await repository.BackfillNormalizedSearchNamesAsync(1));
        var backfilled = await context.Branches.IgnoreQueryFilters()
            .SingleAsync(candidate => candidate.Id == branchId);
        Assert.Equal(MultilingualSearchNormalizer.CurrentProfileVersion, backfilled.SearchProfileVersion);
        Assert.NotNull(backfilled.NormalizedSearchName);

        var (items, totalCount) = await repository
            .GetPagedAsync(1, 10, $"ادارة القاهرة cafe {uniqueSearchTerm}");

        Assert.Equal(1, totalCount);
        Assert.Collection(items, item => Assert.Equal(branchId, item.Id));

        var (legacyItems, legacyCount) = await repository.GetPagedAsync(1, 10, "احمدى");
        Assert.Equal(1, legacyCount);
        Assert.Collection(legacyItems, item => Assert.Equal(legacyBranch.Id, item.Id));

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
                provider.MigrationsAssembly(typeof(PostgreSqlOrganizationCoreDbContext).Assembly.GetName().Name))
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
        var branches = Enumerable.Range(0, 101).Select(index => new Branch
        {
            Id = Guid.NewGuid(),
            Name = $"{searchTerm} branch {index:D3}",
            BusinessUnitId = businessUnit.Id,
            BusinessUnitNavigation = businessUnit,
            TimeZone = "Africa/Cairo",
        }).ToArray();

        context.Add(legalEntity);
        context.Add(businessUnit);
        context.AddRange(branches);
        await context.SaveChangesAsync();

        var tiedTimestamp = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var branchIds = branches.Select(branch => branch.Id).ToArray();
        await context.Branches
            .Where(branch => branchIds.Contains(branch.Id))
            .ExecuteUpdateAsync(update => update.SetProperty(branch => branch.CreatedAt, tiedTimestamp));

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
                provider.MigrationsAssembly(typeof(PostgreSqlOrganizationCoreDbContext).Assembly.GetName().Name))
            .Options;

        var tenantId = Guid.NewGuid();
        await using var context = new PostgreSqlOrganizationCoreDbContext(
            options, databaseOptions, FakeCurrentUser.Authenticated().ForTenant(tenantId));
        await context.Database.MigrateAsync();
        await using var transaction = await context.Database.BeginTransactionAsync();

        var legalEntity = new LegalEntity { Id = Guid.NewGuid(), Name = "Lookup Scope Acceptance", Country = "EG" };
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
            1, 20, search, [tenantId], includePlatformRows: false);

        Assert.Equal(1, totalCount);
        Assert.Collection(items, item => Assert.Equal(tenantBranch.Id, item.Id));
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
                provider.MigrationsAssembly(typeof(PostgreSqlOrganizationCoreDbContext).Assembly.GetName().Name))
            .Options;
        var tenantId = Guid.NewGuid();
        await using var context = new PostgreSqlOrganizationCoreDbContext(
            options, databaseOptions, FakeCurrentUser.Authenticated().ForTenant(tenantId));
        await context.Database.MigrateAsync();
        await using var transaction = await context.Database.BeginTransactionAsync();

        var legalEntity = new LegalEntity { Id = Guid.NewGuid(), Name = "Fuzzy Lookup Acceptance", Country = "EG" };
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
        var sameNameFromAnotherTenant = CreateBranch("Cairo Sports Branch", Guid.NewGuid());
        var platform = CreateBranch("Cairo Platform Branch", null);
        context.AddRange(
            legalEntity,
            businessUnit,
            authorized,
            candidateWithInsufficientSimilarity,
            sameNameFromAnotherTenant,
            platform);
        await context.SaveChangesAsync();

        var (items, totalCount) = await new BranchRepository(context).GetFuzzyLookupPagedAsync(
            1, 20, "cairp", [tenantId], includePlatformRows: false);

        Assert.Equal(1, totalCount);
        Assert.Collection(items, item => Assert.Equal(authorized.Id, item.Id));

        authorized.Name = "London Sports Branch";
        await context.SaveChangesAsync();
        var (renamedItems, renamedCount) = await new BranchRepository(context).GetFuzzyLookupPagedAsync(
            1, 20, "londan", [tenantId], includePlatformRows: false);
        Assert.Equal(1, renamedCount);
        Assert.Collection(renamedItems, item => Assert.Equal(authorized.Id, item.Id));

        authorized.IsDeleted = true;
        await context.SaveChangesAsync();
        var (deletedItems, deletedCount) = await new BranchRepository(context).GetFuzzyLookupPagedAsync(
            1, 20, "londan", [tenantId], includePlatformRows: false);
        Assert.Equal(0, deletedCount);
        Assert.Empty(deletedItems);
        await transaction.RollbackAsync();
    }

    private static void AssertApprovedConnection(string connectionString)
    {
        var parsed = new NpgsqlConnectionStringBuilder(connectionString);
        Assert.Contains(parsed.Host, new[] { "localhost", "127.0.0.1", "::1" }, StringComparer.OrdinalIgnoreCase);
        Assert.Equal(ApprovedDatabase, parsed.Database);
    }
}

public sealed class OrganizationCorePostgreSqlFactAttribute : FactAttribute
{
    public OrganizationCorePostgreSqlFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(
            OrganizationCorePostgreSqlAcceptanceTests.ConnectionVariable)))
        {
            Skip = $"Set {OrganizationCorePostgreSqlAcceptanceTests.ConnectionVariable} to run against the approved isolated PostgreSQL database.";
        }
    }
}


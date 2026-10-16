using Core.Infrastructure.Database;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Infrastructure.Persistence;
using OrganizationCore.Infrastructure.Persistence.Repositories;

namespace OrganizationCore.Application.Tests.Persistence;

/// <summary>
/// Runtime compatibility check for OrganizationCore search on the supported SQL Server provider.
/// It only runs when an explicitly named disposable LocalDB connection is supplied.
/// </summary>
public sealed class OrganizationCoreSqlServerAcceptanceTests
{
    private const string ConnectionVariable = "SCRIPE_ORGCORE_SQLSERVER_TEST";
    private const string ApprovedDatabase = "SCRIPE_SHARED_SF_ORGCORE_SQLSERVER_TEST";

    [Fact]
    public async Task Sql_server_migrations_and_fuzzy_branch_search_work_on_localdb()
    {
        var connectionString = GetApprovedLocalDbConnection();
        var options = new DbContextOptionsBuilder<SqlServerOrganizationCoreDbContext>()
            .UseSqlServer(connectionString, provider =>
                provider.MigrationsAssembly(typeof(SqlServerOrganizationCoreDbContext).Assembly.GetName().Name))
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
            includePlatformRows: false);

        Assert.Equal(1, result.TotalCount);
        Assert.Equal([branch.Id], result.Items.Select(item => item.Id));
        Assert.Equal("cairo sports branch", branch.NormalizedSearchName);
        Assert.NotEmpty(await context.BranchSearchTerms.IgnoreQueryFilters().AsNoTracking()
            .Where(term => term.BranchId == branch.Id)
            .Select(term => term.Term)
            .ToListAsync());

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
            includePlatformRows: false);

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
        await context.BranchSearchTerms.IgnoreQueryFilters()
            .Where(term => term.BranchId == legacyBranch.Id)
            .ExecuteDeleteAsync();
        await context.Branches.IgnoreQueryFilters()
            .Where(candidate => candidate.Id == legacyBranch.Id)
            .ExecuteUpdateAsync(update => update
                .SetProperty(candidate => candidate.NormalizedSearchName, (string?)null)
                .SetProperty(candidate => candidate.SearchProfileVersion, (int?)null)
                .SetProperty(candidate => EF.Property<int?>(candidate, "CandidateIndexVersion"), (int?)null));

        Assert.Equal(1, await repository.BackfillNormalizedSearchNamesAsync(batchSize: 1));
        Assert.Equal(
            BranchSearchCandidateTerms.CurrentIndexVersion,
            await context.Branches.IgnoreQueryFilters()
                .Where(candidate => candidate.Id == legacyBranch.Id)
                .Select(candidate => EF.Property<int?>(candidate, "CandidateIndexVersion"))
                .SingleAsync());
        Assert.Contains(
            BranchSearchCandidateTerms.CurrentIndexMarker,
            await context.BranchSearchTerms.IgnoreQueryFilters().AsNoTracking()
                .Where(term => term.BranchId == legacyBranch.Id)
                .Select(term => term.Term)
                .ToListAsync());

        await transaction.RollbackAsync();
    }

    private static string GetApprovedLocalDbConnection()
    {
        var connectionString = Environment.GetEnvironmentVariable(ConnectionVariable);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException($"Set {ConnectionVariable} to the approved disposable LocalDB database.");
        }

        var builder = new SqlConnectionStringBuilder(connectionString);
        if (!builder.DataSource.Contains("(localdb)", StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(builder.InitialCatalog, ApprovedDatabase, StringComparison.Ordinal) ||
            !builder.IntegratedSecurity)
        {
            throw new InvalidOperationException(
                $"{ConnectionVariable} must use LocalDB, integrated security, and database {ApprovedDatabase}.");
        }

        return connectionString;
    }
}

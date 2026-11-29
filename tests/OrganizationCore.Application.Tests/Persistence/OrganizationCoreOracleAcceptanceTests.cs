using System.Text.RegularExpressions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Infrastructure.Persistence;
using OrganizationCore.Infrastructure.Persistence.Repositories;

namespace OrganizationCore.Application.Tests.Persistence;

/// <summary>
/// Runtime acceptance for OrganizationCore migrations and fuzzy retrieval on an isolated Oracle schema.
/// </summary>
public sealed partial class OrganizationCoreOracleAcceptanceTests
{
    private const string ConnectionVariable = "SCRIPE_ORGCORE_ORACLE_TEST";
    private const string ApprovedUser = "SCRIPE_SHARED_SF_ORGCORE_TEST";

    [OrganizationCoreOracleFact]
    public async Task Oracle_migrations_and_fuzzy_branch_search_work_in_isolated_schema()
    {
        var connectionString = GetApprovedOracleConnection();
        var options = new DbContextOptionsBuilder<OracleOrganizationCoreDbContext>()
            .UseOracle(
                connectionString,
                provider =>
                    provider.MigrationsAssembly(
                        typeof(OracleOrganizationCoreDbContext).Assembly.GetName().Name
                    )
            )
            .Options;
        var databaseOptions = new DatabaseOptions
        {
            Mode = "Single",
            Provider = "Oracle",
            ConnectionString = connectionString,
            EnableRetryOnFailure = false,
        };

        await using var context = new OracleOrganizationCoreDbContext(options, databaseOptions);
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

        var result = await new BranchRepository(context).GetFuzzyLookupPagedAsync(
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

        await transaction.RollbackAsync();
    }

    private static string GetApprovedOracleConnection()
    {
        var connectionString = Environment.GetEnvironmentVariable(ConnectionVariable);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Set {ConnectionVariable} to the approved isolated Oracle schema."
            );
        }

        if (!MyRegex().IsMatch(connectionString))
        {
            throw new InvalidOperationException(
                $"{ConnectionVariable} must connect to loopback only."
            );
        }

        if (!MyRegex1().IsMatch(connectionString))
        {
            throw new InvalidOperationException(
                $"{ConnectionVariable} must use the dedicated {ApprovedUser} schema."
            );
        }

        return connectionString;
    }

    [GeneratedRegex(
        @"(?i)Data Source\s*=\s*(localhost|127\.0\.0\.1|\[::1\])[:/]",
        RegexOptions.Compiled
    )]
    private static partial Regex MyRegex();

    [GeneratedRegex(
        @"(?i)User Id\s*=\s*SCRIPE_SHARED_SF_ORGCORE_TEST(?:;|$)",
        RegexOptions.Compiled
    )]
    private static partial Regex MyRegex1();
}

public sealed class OrganizationCoreOracleFactAttribute : FactAttribute
{
    public OrganizationCoreOracleFactAttribute()
    {
        if (
            string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable("SCRIPE_ORGCORE_ORACLE_TEST")
            )
        )
        {
            Skip =
                "Set SCRIPE_ORGCORE_ORACLE_TEST to the approved isolated loopback Oracle schema to run this acceptance fact.";
        }
    }
}

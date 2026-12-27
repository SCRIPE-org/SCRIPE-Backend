using Core.Infrastructure.Database;
using Hrms.Domain.Entities;
using Hrms.Infrastructure.Persistence;
using Hrms.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit.Abstractions;

namespace Hrms.Application.Tests.Persistence;

/// <summary>
/// Verifies the HRMS migration chain on a dedicated PostgreSQL scratch database.
/// </summary>
public sealed class HrmsPostgreSqlMigrationAcceptanceTests
{
    public const string ConnectionVariable = "SCRIPE_HRMS_MIGRATION_POSTGRESQL_TEST";
    private const string ApprovedDatabasePrefix = "SCRIPE_HRMS_MIGRATION_TEST_";
    private readonly ITestOutputHelper _output;

    public HrmsPostgreSqlMigrationAcceptanceTests(ITestOutputHelper output) => _output = output;

    [PostgreSqlMigrationScratchFact]
    public async Task Applies_current_migrations_and_creates_module_owned_queue_tables()
    {
        var connectionString = Environment.GetEnvironmentVariable(ConnectionVariable)!;
        var parsed = new NpgsqlConnectionStringBuilder(connectionString);
        var isLoopback =
            string.Equals(parsed.Host, "localhost", StringComparison.OrdinalIgnoreCase)
            || System.Net.IPAddress.TryParse(parsed.Host, out var address)
                && System.Net.IPAddress.IsLoopback(address);

        Assert.True(isLoopback, "The HRMS migration target must be loopback.");
        Assert.StartsWith(ApprovedDatabasePrefix, parsed.Database, StringComparison.Ordinal);

        var databaseOptions = new DatabaseOptions
        {
            Mode = "Multi",
            Provider = "PostgreSql",
            ConnectionString = connectionString,
            EnableRetryOnFailure = false,
        };
        var options = new DbContextOptionsBuilder<PostgreSqlHrmsDbContext>()
            .UseNpgsql(
                connectionString,
                provider =>
                    provider.MigrationsAssembly(
                        typeof(PostgreSqlHrmsDbContext).Assembly.GetName().Name
                    )
            )
            .Options;

        await using var context = new PostgreSqlHrmsDbContext(options, databaseOptions);
        await context.Database.MigrateAsync();

        var migrations = context.Database.GetMigrations().ToArray();
        Assert.NotEmpty(migrations);
        Assert.EndsWith("_Init", migrations[0], StringComparison.Ordinal);
        Assert.Equal(migrations, await context.Database.GetAppliedMigrationsAsync());
        Assert.Empty(await context.Database.GetPendingMigrationsAsync());
        Assert.Equal(0, await context.OutboxMessages.AsNoTracking().CountAsync());
        Assert.Equal(0, await context.InboxMessages.AsNoTracking().CountAsync());

        await context.Database.OpenConnectionAsync();
        try
        {
            _output.WriteLine(
                $"postgresql_server_version={context.Database.GetDbConnection().ServerVersion}"
            );
            _output.WriteLine($"database={parsed.Database}");
        }
        finally
        {
            await context.Database.CloseConnectionAsync();
        }
    }

    [PostgreSqlMigrationScratchFact]
    public async Task EmployeeCode_UniqueConstraintPerTenant_EnforcedByDatabase()
    {
        var connectionString = Environment.GetEnvironmentVariable(ConnectionVariable)!;
        var databaseOptions = new DatabaseOptions
        {
            Mode = "Multi",
            Provider = "PostgreSql",
            ConnectionString = connectionString,
            EnableRetryOnFailure = false,
        };
        var options = new DbContextOptionsBuilder<PostgreSqlHrmsDbContext>()
            .UseNpgsql(
                connectionString,
                provider =>
                    provider.MigrationsAssembly(
                        typeof(PostgreSqlHrmsDbContext).Assembly.GetName().Name
                    )
            )
            .Options;

        await using var context = new PostgreSqlHrmsDbContext(options, databaseOptions);
        await context.Database.MigrateAsync();

        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var code = $"EMP-{Guid.NewGuid():N}"[..10].ToUpperInvariant();

        var staff1 = new StaffMember
        {
            Id = Guid.NewGuid(),
            TenantId = tenantA,
            FirstName = "Staff",
            LastName = "One",
            EmployeeCode = code,
            HireDate = DateTime.UtcNow.Date,
            IsActive = true,
        };
        context.Set<StaffMember>().Add(staff1);
        await context.SaveChangesAsync();

        // Cross-tenant: same code in Tenant B MUST succeed
        var staffInTenantB = new StaffMember
        {
            Id = Guid.NewGuid(),
            TenantId = tenantB,
            FirstName = "Staff",
            LastName = "TenantB",
            EmployeeCode = code,
            HireDate = DateTime.UtcNow.Date,
            IsActive = true,
        };
        context.Set<StaffMember>().Add(staffInTenantB);
        await context.SaveChangesAsync();

        // Same-tenant duplicate: MUST throw DbUpdateException with unique violation (23505)
        var duplicateInTenantA = new StaffMember
        {
            Id = Guid.NewGuid(),
            TenantId = tenantA,
            FirstName = "Staff",
            LastName = "Duplicate",
            EmployeeCode = code,
            HireDate = DateTime.UtcNow.Date,
            IsActive = true,
        };
        context.Set<StaffMember>().Add(duplicateInTenantA);

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        var isUniqueViolation = ex.InnerException is PostgresException pg && pg.SqlState == "23505";
        Assert.True(
            isUniqueViolation,
            "Real PostgreSQL must enforce unique constraint on (tenant_id, employee_code)."
        );
    }

    [PostgreSqlMigrationScratchFact]
    public async Task LegacyEmployeeCode_PreservedAndDoesNotDerailNextSequence()
    {
        var connectionString = Environment.GetEnvironmentVariable(ConnectionVariable)!;
        var databaseOptions = new DatabaseOptions
        {
            Mode = "Multi",
            Provider = "PostgreSql",
            ConnectionString = connectionString,
            EnableRetryOnFailure = false,
        };
        var options = new DbContextOptionsBuilder<PostgreSqlHrmsDbContext>()
            .UseNpgsql(
                connectionString,
                provider =>
                    provider.MigrationsAssembly(
                        typeof(PostgreSqlHrmsDbContext).Assembly.GetName().Name
                    )
            )
            .Options;

        await using var context = new PostgreSqlHrmsDbContext(options, databaseOptions);
        await context.Database.MigrateAsync();

        var tenantId = Guid.NewGuid();
        var repo = new StaffMemberRepository(context);

        // 1. Insert a legacy imported record with an alphanumeric backfilled code
        var legacyStaff = new StaffMember
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            FirstName = "Legacy",
            LastName = "Worker",
            EmployeeCode = "EMP-98765432", // 8-char backfill, NOT a 6-digit sequence
            HireDate = DateTime.UtcNow.Date,
            IsActive = true,
        };
        context.Set<StaffMember>().Add(legacyStaff);
        await context.SaveChangesAsync();

        // 2. Next generated code must NOT jump to 98 million; it must cleanly start from EMP-000001
        var nextCode = await repo.GetNextEmployeeCodeAsync(tenantId);
        Assert.Equal("EMP-000001", nextCode);

        // 3. Now insert EMP-000001
        var staff1 = new StaffMember
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            FirstName = "First",
            LastName = "Regular",
            EmployeeCode = nextCode,
            HireDate = DateTime.UtcNow.Date,
            IsActive = true,
        };
        context.Set<StaffMember>().Add(staff1);
        await context.SaveChangesAsync();

        // 4. Next code must sequentially increment to EMP-000002
        var nextCode2 = await repo.GetNextEmployeeCodeAsync(tenantId);
        Assert.Equal("EMP-000002", nextCode2);
    }

    private sealed class PostgreSqlMigrationScratchFactAttribute : FactAttribute
    {
        public PostgreSqlMigrationScratchFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ConnectionVariable)))
                Skip =
                    $"Set {ConnectionVariable} to run against a dedicated loopback HRMS migration scratch database.";
        }
    }
}

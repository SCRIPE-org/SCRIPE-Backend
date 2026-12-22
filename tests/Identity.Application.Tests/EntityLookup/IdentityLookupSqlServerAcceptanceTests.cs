using Core.Application.Abstractions;
using Core.Application.Services;
using Core.Infrastructure.Database;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Repositories;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NSubstitute;
using Xunit.Abstractions;

namespace Identity.Application.Tests.EntityLookup;

/// <summary>
/// Exercises the Identity lookup providers on a dedicated SQL Server LocalDB scratch database.
/// </summary>
public sealed class IdentityLookupSqlServerAcceptanceTests(ITestOutputHelper output)
{
    public const string ConnectionVariable = "SCRIPE_IDENTITY_SQLSERVER_TEST";
    private const string ApprovedDatabase = "SCRIPE_SHARED_SF_IDENTITY_SQLSERVER_TEST";

    [IdentitySqlServerFact]
    public async Task User_and_admin_lookup_match_unicode_queries_and_apply_email_field_restrictions()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.Id.Returns(Guid.NewGuid());

        var suffix = Guid.NewGuid().ToString("N");
        var tenant = new Tenant
        {
            Id = tenantId,
            Code = $"SFSEARCH{suffix}",
            Name = $"Synthetic search tenant {suffix}",
            HierarchyPath = $"/{tenantId}/",
            HierarchyLevel = 0,
            CreatedAt = DateTime.UtcNow,
        };
        var user = new CustomerAccount
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Username = $"sf-user-{suffix}",
            Email = $"sf-search-{suffix}@xn--bcher-kva.test",
            PasswordHash = "synthetic-test-hash",
            FirstName = "Synthetic Search",
        };
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Username = $"sf-admin-{suffix}",
            Email = $"sf-search-{suffix}@xn--bcher-kva.test",
            PasswordHash = "synthetic-test-hash",
        };
        var restrictions = Substitute.For<IRestrictedFieldsResolver>();
        restrictions
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));

        try
        {
            await using (var migrationContext = CreateContext(connectionString, currentUser))
            {
                await migrationContext.Database.MigrateAsync();
                await migrationContext.Database.OpenConnectionAsync();
                output.WriteLine(
                    $"Provider={migrationContext.Database.ProviderName}; "
                        + $"ServerVersion={migrationContext.Database.GetDbConnection().ServerVersion}; "
                        + $"Database={migrationContext.Database.GetDbConnection().Database}"
                );
            }

            await using (var context = CreateContext(connectionString, currentUser))
            {
                context.Tenants.Add(tenant);
                context.CustomerAccounts.Add(user);
                context.Users.Add(admin);
                await context.SaveChangesAsync();

                var userProvider = new IdentityCustomerAccountLookupProvider(
                    new CustomerAccountRepository(context),
                    restrictions
                );
                var adminProvider = new IdentityAdminLookupProvider(
                    new UserRepository(context, currentUser),
                    restrictions
                );
                var scope = EntityLookupScope.ForTenants([tenantId]);
                var query = $"sf-search-{suffix}@bücher.test";

                var userPage = await userProvider.SearchAsync(
                    new EntityLookupRequest(
                        IdentityCustomerAccountLookupProvider.CustomerAccountKey,
                        query,
                        1,
                        10
                    ),
                    scope,
                    default
                );
                var adminPage = await adminProvider.SearchAsync(
                    new EntityLookupRequest(IdentityAdminLookupProvider.AdminKey, query, 1, 10),
                    scope,
                    default
                );

                Assert.Equal(1, userPage.TotalCount);
                Assert.Equal(user.Id, Assert.Single(userPage.Items).Item.Id);
                Assert.Equal(1, adminPage.TotalCount);
                Assert.Equal(admin.Id, Assert.Single(adminPage.Items).Item.Id);

                restrictions
                    .GetRestrictedFieldsAsync("customer-accounts", Arg.Any<CancellationToken>())
                    .Returns(
                        Task.FromResult(
                            new HashSet<string>(
                                [nameof(CustomerAccount.Email)],
                                StringComparer.OrdinalIgnoreCase
                            )
                        )
                    );
                restrictions
                    .GetRestrictedFieldsAsync("admins", Arg.Any<CancellationToken>())
                    .Returns(
                        Task.FromResult(
                            new HashSet<string>(
                                [nameof(global::Identity.Domain.Entities.User.Email)],
                                StringComparer.OrdinalIgnoreCase
                            )
                        )
                    );

                var hiddenUserPage = await userProvider.SearchAsync(
                    new EntityLookupRequest(
                        IdentityCustomerAccountLookupProvider.CustomerAccountKey,
                        query,
                        1,
                        10
                    ),
                    scope,
                    default
                );
                var hiddenAdminPage = await adminProvider.SearchAsync(
                    new EntityLookupRequest(IdentityAdminLookupProvider.AdminKey, query, 1, 10),
                    scope,
                    default
                );
                Assert.Empty(hiddenUserPage.Items);
                Assert.Equal(0, hiddenUserPage.TotalCount);
                Assert.Empty(hiddenAdminPage.Items);
                Assert.Equal(0, hiddenAdminPage.TotalCount);
            }

            await using (var migrationContext = CreateContext(connectionString, currentUser))
            {
                var appliedMigrations = (
                    await migrationContext.Database.GetAppliedMigrationsAsync()
                ).ToArray();
                Assert.True(appliedMigrations.Length >= 2);
                Assert.EndsWith(
                    "_IdentityEnforceModuleSchema",
                    appliedMigrations[^1],
                    StringComparison.Ordinal
                );

                var migrator = migrationContext.GetService<IMigrator>();
                await migrator.MigrateAsync(appliedMigrations[^2]);
                await migrationContext.Database.MigrateAsync();
            }

            await using (var verificationContext = CreateContext(connectionString, currentUser))
            {
                var persistedUser = await verificationContext
                    .CustomerAccounts.IgnoreQueryFilters()
                    .AsNoTracking()
                    .SingleAsync(row => row.Id == user.Id);
                var persistedAdmin = await verificationContext
                    .Users.IgnoreQueryFilters()
                    .AsNoTracking()
                    .SingleAsync(row => row.Id == admin.Id);
                Assert.Equal(user.Email, persistedUser.Email);
                Assert.Equal(admin.Email, persistedAdmin.Email);
            }
        }
        finally
        {
            await using var cleanup = CreateContext(connectionString, currentUser);
            await cleanup
                .CustomerAccounts.IgnoreQueryFilters()
                .Where(row => row.Id == user.Id)
                .ExecuteDeleteAsync();
            await cleanup
                .Users.IgnoreQueryFilters()
                .Where(row => row.Id == admin.Id)
                .ExecuteDeleteAsync();
            await cleanup
                .Tenants.IgnoreQueryFilters()
                .Where(row => row.Id == tenant.Id)
                .ExecuteDeleteAsync();
        }
    }

    private static SqlServerIdentityDbContext CreateContext(
        string connectionString,
        ICurrentUser currentUser
    )
    {
        var options = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        return new SqlServerIdentityDbContext(
            options,
            new DatabaseOptions
            {
                Mode = "Single",
                Provider = "SqlServer",
                ConnectionString = connectionString,
                EnableRetryOnFailure = false,
            },
            currentUser
        );
    }

    private static string RequireApprovedConnection()
    {
        var connectionString = Environment.GetEnvironmentVariable(ConnectionVariable);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Set {ConnectionVariable} to the approved SQL Server LocalDB scratch database."
            );
        }

        var parsed = new SqlConnectionStringBuilder(connectionString);
        var isLocalDb = parsed.DataSource.Contains("(localdb)", StringComparison.OrdinalIgnoreCase);
        var usesIntegratedAuth =
            parsed.IntegratedSecurity
            && string.IsNullOrWhiteSpace(parsed.UserID)
            && string.IsNullOrWhiteSpace(parsed.Password);
        if (
            !isLocalDb
            || !usesIntegratedAuth
            || !string.Equals(parsed.InitialCatalog, ApprovedDatabase, StringComparison.Ordinal)
        )
        {
            throw new InvalidOperationException(
                "Identity SQL Server acceptance requires the exact dedicated LocalDB scratch database and integrated authentication."
            );
        }

        return connectionString;
    }
}

public sealed class IdentitySqlServerFactAttribute : FactAttribute
{
    public IdentitySqlServerFactAttribute()
    {
        if (
            string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable(
                    IdentityLookupSqlServerAcceptanceTests.ConnectionVariable
                )
            )
        )
        {
            Skip =
                "Set the approved Identity SQL Server LocalDB scratch database to run this acceptance test.";
        }
    }
}

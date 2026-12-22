using System.Net;
using Core.Application.Abstractions;
using Core.Application.Services;
using Core.Infrastructure.Database;
using Identity.Application.Services;
using Identity.Application.Tests.Persistence;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NSubstitute;
using Xunit.Abstractions;

namespace Identity.Application.Tests.EntityLookup;

/// <summary>
/// Exercises the registered Identity lookup providers and their owning repositories on PostgreSQL.
/// The test is limited to the explicitly approved loopback scratch database.
/// </summary>
[Collection("IdentityPostgreSqlApi")]
public sealed class IdentityLookupPostgreSqlAcceptanceTests
{
    private const string ConnectionVariable = "SCRIPE_IDENTITY_POSTGRESQL_TEST";
    private const string ApprovedDatabase = "SCRIPE_SHARED_SF_API_TEST";
    private readonly ITestOutputHelper _output;

    public IdentityLookupPostgreSqlAcceptanceTests(ITestOutputHelper output) => _output = output;

    [IdentityPostgreSqlFact]
    public async Task User_and_admin_lookup_match_unicode_queries_to_ascii_idna_emails()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var suffix = Guid.NewGuid().ToString("N");
        var normalizedEmail = $"sf-search-{suffix}@xn--bcher-kva.test";
        var query = $"sf-search-{suffix}@bücher.test";
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.Id.Returns(actorId);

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
            Email = normalizedEmail,
            PasswordHash = "synthetic-test-hash",
            FirstName = "Synthetic Search",
        };
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Username = $"sf-admin-{suffix}",
            Email = normalizedEmail,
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
                _output.WriteLine(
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

                var resolvedUser = await userProvider.ResolveAsync(
                    IdentityCustomerAccountLookupProvider.CustomerAccountKey,
                    user.Id,
                    scope,
                    default
                );
                var resolvedAdmin = await adminProvider.ResolveAsync(
                    IdentityAdminLookupProvider.AdminKey,
                    admin.Id,
                    scope,
                    default
                );
                Assert.Equal(user.Id, resolvedUser?.Item.Id);
                Assert.Equal(user.Username, resolvedUser?.Item.Secondary);
                Assert.Equal(admin.Id, resolvedAdmin?.Item.Id);
                Assert.Equal(admin.Username, resolvedAdmin?.Item.Secondary);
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

    private static PostgreSqlIdentityDbContext CreateContext(
        string connectionString,
        ICurrentUser currentUser
    )
    {
        var options = new DbContextOptionsBuilder<PostgreSqlIdentityDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        return new PostgreSqlIdentityDbContext(
            options,
            new DatabaseOptions
            {
                Mode = "Single",
                Provider = "PostgreSql",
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
                $"Set {ConnectionVariable} to the approved loopback PostgreSQL scratch database."
            );
        }

        var parsed = new NpgsqlConnectionStringBuilder(connectionString);
        var isLoopback =
            string.Equals(parsed.Host, "localhost", StringComparison.OrdinalIgnoreCase)
            || (IPAddress.TryParse(parsed.Host, out var address) && IPAddress.IsLoopback(address));
        if (
            !isLoopback
            || !string.Equals(parsed.Database, ApprovedDatabase, StringComparison.Ordinal)
        )
        {
            throw new InvalidOperationException(
                "Identity lookup acceptance requires the exact approved loopback scratch database."
            );
        }

        return connectionString;
    }
}

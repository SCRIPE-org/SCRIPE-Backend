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
    public async Task User_and_customer_account_lookup_match_unicode_queries_to_ascii_idna_emails()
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
        var customerAccount = new CustomerAccount
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Username = $"sf-user-{suffix}",
            Email = normalizedEmail,
            PasswordHash = "synthetic-test-hash",
            FirstName = "Synthetic Search",
        };
        var operationalUser = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Username = $"sf-operationalUser-{suffix}",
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
                context.CustomerAccounts.Add(customerAccount);
                context.Users.Add(operationalUser);
                await context.SaveChangesAsync();

                var customerAccountProvider = new IdentityCustomerAccountLookupProvider(
                    new CustomerAccountRepository(context),
                    restrictions
                );
                var userProvider = new IdentityUserLookupProvider(
                    new UserRepository(context, currentUser),
                    restrictions
                );
                var scope = EntityLookupScope.ForTenants([tenantId]);

                var customerAccountPage = await customerAccountProvider.SearchAsync(
                    new EntityLookupRequest(
                        IdentityCustomerAccountLookupProvider.CustomerAccountKey,
                        query,
                        1,
                        10
                    ),
                    scope,
                    default
                );
                var userPage = await userProvider.SearchAsync(
                    new EntityLookupRequest(IdentityUserLookupProvider.UserKey, query, 1, 10),
                    scope,
                    default
                );

                Assert.Equal(1, customerAccountPage.TotalCount);
                Assert.Equal(customerAccount.Id, Assert.Single(customerAccountPage.Items).Item.Id);
                Assert.Equal(1, userPage.TotalCount);
                Assert.Equal(operationalUser.Id, Assert.Single(userPage.Items).Item.Id);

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
                    .GetRestrictedFieldsAsync("users", Arg.Any<CancellationToken>())
                    .Returns(
                        Task.FromResult(
                            new HashSet<string>(
                                [nameof(global::Identity.Domain.Entities.User.Email)],
                                StringComparer.OrdinalIgnoreCase
                            )
                        )
                    );

                var hiddenCustomerAccountPage = await customerAccountProvider.SearchAsync(
                    new EntityLookupRequest(
                        IdentityCustomerAccountLookupProvider.CustomerAccountKey,
                        query,
                        1,
                        10
                    ),
                    scope,
                    default
                );
                var hiddenUserPage = await userProvider.SearchAsync(
                    new EntityLookupRequest(IdentityUserLookupProvider.UserKey, query, 1, 10),
                    scope,
                    default
                );

                Assert.Empty(hiddenCustomerAccountPage.Items);
                Assert.Equal(0, hiddenCustomerAccountPage.TotalCount);
                Assert.Empty(hiddenUserPage.Items);
                Assert.Equal(0, hiddenUserPage.TotalCount);

                var resolvedCustomerAccount = await customerAccountProvider.ResolveAsync(
                    IdentityCustomerAccountLookupProvider.CustomerAccountKey,
                    customerAccount.Id,
                    scope,
                    default
                );
                var resolvedUser = await userProvider.ResolveAsync(
                    IdentityUserLookupProvider.UserKey,
                    operationalUser.Id,
                    scope,
                    default
                );
                Assert.Equal(customerAccount.Id, resolvedCustomerAccount?.Item.Id);
                Assert.Equal(customerAccount.Username, resolvedCustomerAccount?.Item.Secondary);
                Assert.Equal(operationalUser.Id, resolvedUser?.Item.Id);
                Assert.Equal(operationalUser.Username, resolvedUser?.Item.Secondary);
            }
        }
        finally
        {
            await using var cleanup = CreateContext(connectionString, currentUser);
            await cleanup
                .CustomerAccounts.IgnoreQueryFilters()
                .Where(row => row.Id == customerAccount.Id)
                .ExecuteDeleteAsync();
            await cleanup
                .Users.IgnoreQueryFilters()
                .Where(row => row.Id == operationalUser.Id)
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

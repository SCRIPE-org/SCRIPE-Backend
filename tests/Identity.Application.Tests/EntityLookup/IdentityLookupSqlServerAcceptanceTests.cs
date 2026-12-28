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
using Microsoft.EntityFrameworkCore.Storage;
using NSubstitute;
using TestCommon.Persistence;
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
    public async Task Customer_account_and_user_lookup_match_unicode_queries_and_apply_email_field_restrictions()
    {
        var connectionString = RequireApprovedConnection(
            Environment.GetEnvironmentVariable(ConnectionVariable)
        );
        var tenantId = Guid.NewGuid();
        var groupId = Guid.NewGuid();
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
        var customerAccount = new CustomerAccount
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Username = $"sf-customerAccount-{suffix}",
            Email = $"sf-search-{suffix}@xn--bcher-kva.test",
            PasswordHash = "synthetic-test-hash",
            FirstName = "Synthetic Search",
        };
        var operationalUser = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Username = $"sf-operationalUser-{suffix}",
            Email = $"sf-search-{suffix}@xn--bcher-kva.test",
            PasswordHash = "synthetic-test-hash",
        };
        var restrictions = Substitute.For<IRestrictedFieldsResolver>();
        restrictions
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));

        await using (var migrationContext = CreateContext(connectionString, currentUser))
        {
            // Create fails if the catalog already exists. Never roll back an existing database.
            await migrationContext.GetService<IRelationalDatabaseCreator>().CreateAsync();
            await VerifyContactsGrantsAsync(
                migrationContext,
                tenant,
                customerAccount,
                operationalUser,
                groupId
            );
            await migrationContext.Database.OpenConnectionAsync();
            output.WriteLine(
                $"Provider={migrationContext.Database.ProviderName}; "
                    + $"ServerVersion={migrationContext.Database.GetDbConnection().ServerVersion}; "
                    + $"Database={migrationContext.Database.GetDbConnection().Database}"
            );
        }

        try
        {
            await using (var context = CreateContext(connectionString, currentUser))
            {
                var customerAccountProvider = new IdentityCustomerAccountLookupProvider(
                    new CustomerAccountRepository(context),
                    restrictions
                );
                var userProvider = new IdentityUserLookupProvider(
                    new UserRepository(context, currentUser),
                    restrictions
                );
                var scope = EntityLookupScope.ForTenants([tenantId]);
                var query = $"sf-search-{suffix}@bücher.test";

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

                var resolvedCustomer = await customerAccountProvider.ResolveAsync(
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
                Assert.Equal(customerAccount.Id, resolvedCustomer?.Item.Id);
                Assert.Equal(customerAccount.Username, resolvedCustomer?.Item.Secondary);
                Assert.Equal(operationalUser.Id, resolvedUser?.Item.Id);
                Assert.Equal(operationalUser.Username, resolvedUser?.Item.Secondary);
            }

            await using (var verificationContext = CreateContext(connectionString, currentUser))
            {
                var persistedCustomerAccount = await verificationContext
                    .CustomerAccounts.IgnoreQueryFilters()
                    .AsNoTracking()
                    .SingleAsync(row => row.Id == customerAccount.Id);
                var persistedUser = await verificationContext
                    .Users.IgnoreQueryFilters()
                    .AsNoTracking()
                    .SingleAsync(row => row.Id == operationalUser.Id);
                Assert.False(persistedCustomerAccount.IsDeleted);
                Assert.False(persistedUser.IsDeleted);
                Assert.Equal(tenantId, persistedCustomerAccount.TenantId);
                Assert.Equal(tenantId, persistedUser.TenantId);
                Assert.Equal(customerAccount.Email, persistedCustomerAccount.Email);
                Assert.Equal(operationalUser.Email, persistedUser.Email);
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
            // Group restrictions cascade from the group, whose tenant FK restricts deletion.
            await cleanup
                .UserGroups.IgnoreQueryFilters()
                .Where(row => row.Id == groupId && row.TenantId == tenantId)
                .ExecuteDeleteAsync();
            await cleanup
                .Tenants.IgnoreQueryFilters()
                .Where(row => row.Id == tenant.Id)
                .ExecuteDeleteAsync();
        }
    }

    private static async Task VerifyContactsGrantsAsync(
        SqlServerIdentityDbContext context,
        Tenant tenant,
        CustomerAccount customer,
        global::Identity.Domain.Entities.User operationalUser,
        Guid groupId
    )
    {
        // Start on the real Init schema. Archived operations must not change its history.
        var chain = context.Database.GetMigrations().ToArray();
        Assert.Equal("20261227142506_Init", chain.First());
        Assert.DoesNotContain("20261222194320_PreserveOperationalUserGrants", chain);
        Assert.DoesNotContain("20261226000205_PreserveContactsIdentityGrants", chain);
        await context.Database.MigrateAsync();
        Assert.Equal(chain, await context.Database.GetAppliedMigrationsAsync());

        var role = new Role
        {
            Id = Guid.NewGuid(),
            Code = "synthetic-contact-reader",
            NameEn = "Synthetic reader",
            NameAr = "\u0642\u0627\u0631\u0626 \u062a\u062c\u0631\u064a\u0628\u064a",
            CreatedAt = DateTime.UtcNow,
        };
        var cases = new[]
        {
            (Old: "parties", New: "contacts", Before: "linkedAdminId", After: "linkedUserId"),
            (Old: "contact-points", New: "contact-points", Before: "partyId", After: "contactId"),
            (
                Old: "merge-candidates",
                New: "merge-candidates",
                Before: "primaryPartyId",
                After: "primaryContactId"
            ),
        };
        var grants = cases
            .Select(item => new RolePermission
            {
                Id = Guid.NewGuid(),
                Role = role,
                Permission = new Permission
                {
                    Id = Guid.NewGuid(),
                    Resource = item.Old,
                    Action = "view",
                    RequiredModule = "PartyKernel",
                    CreatedAt = DateTime.UtcNow,
                },
                RestrictedFieldsJson = $"[\"{item.Before}\",\"unchanged\"]",
                CreatedAt = DateTime.UtcNow,
            })
            .ToArray();
        // Exercise the two persisted permission sources that share the scope-token check.
        var group = new UserGroup
        {
            Id = groupId,
            TenantId = tenant.Id,
            Code = "synthetic-contact-group",
            NameEn = role.NameEn,
            NameAr = role.NameAr,
            CreatedAt = DateTime.UtcNow,
        };
        var restriction = new UserGroupRestriction
        {
            Id = Guid.NewGuid(),
            UserGroup = group,
            PermissionCode = "parties.view",
            RestrictedFieldsJson = "[\"linkedAdminId\",\"unchanged\"]",
            CreatedAt = DateTime.UtcNow,
        };
        var workspace = new Workspace
        {
            Id = Guid.NewGuid(),
            Key = "party-kernel",
            NameEn = role.NameEn,
            NameAr = role.NameAr,
            RequiredPermission = "parties.view",
            CreatedAt = DateTime.UtcNow,
        };
        context.UserGroupRestrictions.Add(restriction);
        context.Workspaces.Add(workspace);
        context.Tenants.Add(tenant);
        context.CustomerAccounts.Add(customer);
        context.Users.Add(operationalUser);
        context.RolePermissions.AddRange(grants);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
        await AssertGrantsAsync(false);

        // First prove that a rolled-back conversion leaves the original grants intact.
        var migration =
            new global::Identity.Infrastructure.Migrations.SqlServer.PreserveContactsIdentityGrants();
        await using (var trial = await context.Database.BeginTransactionAsync())
        {
            await RetainedSqlServerOperation.ApplyAsync(context, migration, reverse: false);
            await AssertGrantsAsync(true);
            await trial.RollbackAsync();
        }
        await AssertGrantsAsync(false);

        foreach (var forward in new[] { true, false, true })
        {
            await using (var transaction = await context.Database.BeginTransactionAsync())
            {
                await RetainedSqlServerOperation.ApplyAsync(context, migration, reverse: !forward);
                await AssertGrantsAsync(forward);
                await transaction.CommitAsync();
            }
            Assert.Equal(chain, await context.Database.GetAppliedMigrationsAsync());
            await AssertGrantsAsync(forward);
        }

        // The second head update must be a no-op for both history and persisted grants.
        for (var attempt = 0; attempt < 2; attempt++)
        {
            await context.Database.MigrateAsync();
            Assert.Equal(chain, await context.Database.GetAppliedMigrationsAsync());
            Assert.Empty(await context.Database.GetPendingMigrationsAsync());
            await AssertGrantsAsync(true);
        }

        async Task AssertGrantsAsync(bool forward)
        {
            var expectedCode = forward ? "contacts.view" : "parties.view";
            var mask = await context
                .UserGroupRestrictions.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(row => row.UserGroupId == group.Id)
                .Select(row => new
                {
                    row.Id,
                    row.UserGroup.TenantId,
                    row.PermissionCode,
                    row.RestrictedFieldsJson,
                    IsDeleted = row.IsDeleted || row.UserGroup.IsDeleted,
                })
                .SingleAsync();
            Assert.Equal(restriction.Id, mask.Id);
            Assert.Equal(tenant.Id, mask.TenantId);
            Assert.False(mask.IsDeleted);
            Assert.Equal(expectedCode, mask.PermissionCode);
            Assert.Equal(
                forward ? "[\"linkedUserId\",\"unchanged\"]" : "[\"linkedAdminId\",\"unchanged\"]",
                mask.RestrictedFieldsJson
            );

            var entry = await context
                .Workspaces.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(row => row.Id == workspace.Id)
                .Select(row => new
                {
                    row.Key,
                    row.RequiredPermission,
                    row.IsDeleted,
                })
                .SingleAsync();
            Assert.False(entry.IsDeleted);
            Assert.Equal(forward ? "contacts" : "party-kernel", entry.Key);
            Assert.Equal(expectedCode, entry.RequiredPermission);

            var rows = await context
                .RolePermissions.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(row => row.RoleId == role.Id)
                .OrderBy(row => row.Id)
                .Select(row => new
                {
                    row.Id,
                    row.PermissionId,
                    IsDeleted = row.IsDeleted || row.Role.IsDeleted || row.Permission.IsDeleted,
                    row.Permission.Resource,
                    row.Permission.Action,
                    row.Permission.RequiredModule,
                    row.RestrictedFieldsJson,
                })
                .Take(grants.Length + 1)
                .ToListAsync();
            Assert.Equal(grants.Length, rows.Count);
            foreach (var (grant, item) in grants.Zip(cases))
            {
                var row = Assert.Single(rows, row => row.Id == grant.Id);
                Assert.False(row.IsDeleted);
                Assert.Equal(grant.Permission.Id, row.PermissionId);
                Assert.Equal(forward ? item.New : item.Old, row.Resource);
                Assert.Equal("view", row.Action);
                Assert.Equal(forward ? "Contacts" : "PartyKernel", row.RequiredModule);
                var field = forward ? item.After : item.Before;
                Assert.Equal($"[\"{field}\",\"unchanged\"]", row.RestrictedFieldsJson);
            }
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

    [Fact]
    public void ScratchCatalogMustBelongToTheNamedLocalInstance()
    {
        var suffix = Guid.NewGuid().ToString("N");
        var target = new SqlConnectionStringBuilder
        {
            DataSource = $@"(localdb)\IdentityLookup_{suffix}",
            InitialCatalog = $"{ApprovedDatabase}_{suffix}",
            IntegratedSecurity = true,
        };
        Assert.Equal(target.ConnectionString, RequireApprovedConnection(target.ConnectionString));

        void Reject(Action<SqlConnectionStringBuilder> change)
        {
            var other = new SqlConnectionStringBuilder(target.ConnectionString);
            change(other);
            Assert.Throws<InvalidOperationException>(() =>
                RequireApprovedConnection(other.ConnectionString)
            );
        }

        Reject(c => c.DataSource = @"remote\(localdb)\other");
        Reject(c => c.DataSource = @"(localdb)\MSSQLLocalDB");
        Reject(c => c.InitialCatalog = $"{ApprovedDatabase}_{Guid.NewGuid():N}");
        Reject(c => c.InitialCatalog = ApprovedDatabase);
        Reject(c =>
        {
            c.DataSource = target.DataSource.ToUpperInvariant();
            c.InitialCatalog = ApprovedDatabase;
        });
        Reject(c => c.AttachDBFilename = "other.mdf");
        Reject(c => c.FailoverPartner = "other");
        Reject(c => c.IntegratedSecurity = false);
    }

    private static string RequireApprovedConnection(string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Set {ConnectionVariable} to the approved SQL Server LocalDB scratch database."
            );
        }

        var parsed = new SqlConnectionStringBuilder(connectionString);
        const string prefix = @"(localdb)\";
        const string isolated = "IdentityLookup_";
        var instance = parsed.DataSource.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? parsed.DataSource[prefix.Length..]
            : "";
        var validInstance =
            instance.Length is > 0 and <= 128
            && instance.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-');
        var approved = parsed.InitialCatalog == ApprovedDatabase;
        if (instance.StartsWith(isolated, StringComparison.OrdinalIgnoreCase))
        {
            var suffix = instance[isolated.Length..];
            approved =
                Guid.TryParseExact(suffix, "N", out var id)
                && id.ToString("N") == suffix
                && parsed.InitialCatalog == $"{ApprovedDatabase}_{suffix}";
        }
        var usesIntegratedAuth =
            parsed.IntegratedSecurity
            && string.IsNullOrWhiteSpace(parsed.UserID)
            && string.IsNullOrWhiteSpace(parsed.Password);
        if (
            !validInstance
            || !approved
            || parsed.AttachDBFilename.Length != 0
            || parsed.FailoverPartner.Length != 0
            || parsed.Authentication != SqlAuthenticationMethod.NotSpecified
            || !usesIntegratedAuth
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

using Core.Application.Abstractions.Seeding;
using Identity.Application.Tests.TestSupport;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Identity.Application.Tests.Seeding;

public sealed class PermissionGrantReconciliationTests
{
    [Theory]
    [InlineData("view")]
    [InlineData("create")]
    [InlineData("import")]
    [InlineData("export")]
    [InlineData("update")]
    [InlineData("delete")]
    [InlineData("reset_password")]
    [InlineData("impersonate")]
    public async Task RetainedCustomerGrantCannotBecomeOperational(string action)
    {
        await using var db = IdentityTestDbContextFactory.Create(null);
        var customer = Stored("users", action);
        var operational = Stored("admins", action);
        customer.RequiredFeature = action switch
        {
            "impersonate" => "Identity.Impersonation.Enabled",
            "import" => "Identity.BulkProvisioning",
            _ => "Identity.Users.Enabled",
        };
        db.Permissions.AddRange(customer, operational);
        AddGrants(db, customer.Id);
        AddGrants(db, operational.Id);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var failure = await Record.ExceptionAsync(() => SyncAsync(db));
        var persisted = await db.Permissions.IgnoreQueryFilters().AsNoTracking().ToListAsync();
        Assert.DoesNotContain(persisted, p => p.Id == customer.Id && p.DescriptionEn != null);
        Assert.Equal(2, persisted.Count);
        Assert.Contains(persisted, p =>
            p.Id == operational.Id && p.Resource == "admins" && !p.IsDeleted
        );
        Assert.Contains(persisted, p =>
            p.Id == customer.Id && p.Resource == "users" && p.DescriptionEn == null
        );
        Assert.Equal(2, await db.Set<RolePermission>().IgnoreQueryFilters().CountAsync());
        Assert.Equal(2, await db.Set<TenantPermission>().IgnoreQueryFilters().CountAsync());
        AssertBlocked(db, failure);
    }

    [Theory]
    [InlineData("users", "view", false)]
    [InlineData("users", "assign_group", false)]
    [InlineData("users", "unlock", false)]
    [InlineData("admins", "view_details", false)]
    [InlineData("ADMINS", "VIEW", true)]
    public async Task IncompleteRetainedCatalogCannotBeAdoptedOrPruned(
        string resource,
        string action,
        bool deleted
    )
    {
        await using var db = IdentityTestDbContextFactory.Create(null);
        db.Permissions.Add(Stored(resource, action, deleted));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var error = await Record.ExceptionAsync(() => SyncAsync(db));
        AssertBlocked(db, error);
        Assert.Equal(1, await db.Permissions.IgnoreQueryFilters().CountAsync());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OccupiedCustomerDestinationMustNotAbsorbGrants(bool deleted)
    {
        await using var db = IdentityTestDbContextFactory.Create(null);
        var source = Stored("users", "view");
        var occupied = Stored("customer-accounts", "view", deleted);
        source.RequiredFeature = "Identity.Users.Enabled";
        occupied.RequiredFeature = "Identity.CustomerAccounts.Enabled";
        db.Permissions.AddRange(source, occupied);
        AddGrants(db, source.Id);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var error = await Record.ExceptionAsync(() => SyncAsync(db));
        AssertBlocked(db, error);
        Assert.Equal(
            source.Id,
            (await db.Set<RolePermission>().IgnoreQueryFilters().SingleAsync()).PermissionId
        );
        Assert.Equal(
            source.Id,
            (await db.Set<TenantPermission>().IgnoreQueryFilters().SingleAsync()).PermissionId
        );
    }

    [Theory]
    [InlineData("retired")]
    [InlineData("custom")]
    [InlineData("inactive")]
    [InlineData("deleted")]
    [InlineData("duplicate")]
    [InlineData("feature")]
    public async Task StartupRejectsAmbiguousOwnershipBeforeUpdatingMetadata(string conflict)
    {
        await using var db = IdentityTestDbContextFactory.Create(null);
        var initial = await SyncAsync(db);
        var customer = Assert.Single(initial, p =>
            p.Resource == "customer-accounts" && p.Action == "view"
        );
        var operational = Assert.Single(initial, p => p.Resource == "users" && p.Action == "view");
        operational.DescriptionEn = "Preserve until verified";
        AddGrants(db, operational.Id);
        switch (conflict)
        {
            case "retired":
                db.Permissions.Add(Stored("admins", "view", true));
                break;
            case "custom":
                customer.IsSystem = false;
                break;
            case "inactive":
                customer.IsActive = false;
                break;
            case "deleted":
                customer.IsDeleted = true;
                break;
            case "duplicate":
                var duplicate = Stored("USERS", "VIEW");
                duplicate.RequiredFeature = operational.RequiredFeature;
                db.Permissions.Add(duplicate);
                break;
            case "feature":
                customer.RequiredFeature = operational.RequiredFeature;
                break;
        }
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var error = await Record.ExceptionAsync(() =>
            PermissionSeeder.SyncFromProvidersAsync(
                db,
                [new IdentityPermissionProvider()],
                NullLogger.Instance,
                CancellationToken.None
            )
        );
        AssertBlocked(db, error);
        var unchanged = await db
            .Permissions.IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync(p => p.Id == operational.Id);
        Assert.Equal("Preserve until verified", unchanged.DescriptionEn);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PartialProviderCannotAdoptTheFormerCustomerCode(bool throughAlias)
    {
        await using var db = IdentityTestDbContextFactory.Create(null);
        var retained = Stored("users", "view");
        retained.RequiredFeature = "Identity.Users.Enabled";
        db.Permissions.Add(retained);
        AddGrants(db, retained.Id);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var error = await Record.ExceptionAsync(() =>
            PermissionSeeder.SyncFromProvidersAsync(
                db,
                [new SingleActionProvider(throughAlias)],
                NullLogger.Instance,
                CancellationToken.None
            )
        );
        AssertBlocked(db, error);
    }

    [Fact]
    public async Task CurrentCatalogCanRefreshUnrelatedMetadata()
    {
        await using var db = IdentityTestDbContextFactory.Create(null);
        var initial = await SyncAsync(db);
        var roleAssignment = Assert.Single(initial, p =>
            p.Resource == "users" && p.Action == "assign_roles"
        );
        var feature = roleAssignment.RequiredFeature;
        roleAssignment.RequiredFeature = "Obsolete";
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var refreshed = await SyncAsync(db);
        Assert.Equal(
            feature,
            Assert.Single(refreshed, p => p.Id == roleAssignment.Id).RequiredFeature
        );
    }

    private sealed class SingleActionProvider(bool throughAlias) : IModulePermissionProvider
    {
        public string ModuleName => "Identity";

        public IReadOnlyList<PermissionDefinition> GetPermissions()
        {
            var view = new IdentityPermissionProvider()
                .GetPermissions()
                .Single(d => d.Code == "users.view");
            return
            [
                throughAlias
                    ? view with
                    {
                        Resource = "another-resource",
                        RenamedFrom = ["users.view"],
                    }
                    : view,
            ];
        }
    }

    [Fact]
    public async Task FreshAndRepeatedBootstrapPreserveBothGrantOwners()
    {
        await using var db = IdentityTestDbContextFactory.Create(null);
        var initial = await SyncAsync(db);
        var customer = Assert.Single(initial, p =>
            p.Resource == "customer-accounts" && p.Action == "view"
        );
        var operational = Assert.Single(initial, p => p.Resource == "users" && p.Action == "view");
        Assert.NotEqual(customer.Id, operational.Id);
        AddGrants(db, customer.Id);
        AddGrants(db, operational.Id);
        await db.SaveChangesAsync();
        var beforeRoles = await db.Set<RolePermission>()
            .IgnoreQueryFilters()
            .OrderBy(x => x.Id)
            .ToListAsync();
        var beforeTenants = await db.Set<TenantPermission>()
            .IgnoreQueryFilters()
            .OrderBy(x => x.Id)
            .ToListAsync();
        db.ChangeTracker.Clear();

        var repeated = await SyncAsync(db);
        Assert.Equal(initial.Count, repeated.Count);
        Assert.Contains(repeated, p => p.Resource == "users" && p.Id == operational.Id);
        Assert.Contains(repeated, p => p.Resource == "customer-accounts" && p.Id == customer.Id);
        var afterRoles = await db.Set<RolePermission>()
            .IgnoreQueryFilters()
            .OrderBy(x => x.Id)
            .ToListAsync();
        var afterTenants = await db.Set<TenantPermission>()
            .IgnoreQueryFilters()
            .OrderBy(x => x.Id)
            .ToListAsync();
        Assert.Equal(
            beforeRoles.Select(x =>
                (
                    x.Id,
                    x.RoleId,
                    x.PermissionId,
                    x.ScopeOverride,
                    x.RecordScope,
                    x.RestrictedFieldsJson
                )
            ),
            afterRoles.Select(x =>
                (
                    x.Id,
                    x.RoleId,
                    x.PermissionId,
                    x.ScopeOverride,
                    x.RecordScope,
                    x.RestrictedFieldsJson
                )
            )
        );
        Assert.Equal(
            beforeTenants.Select(x =>
                (x.Id, x.TenantId, x.PermissionId, x.AssignedBy, x.AssignedAt)
            ),
            afterTenants.Select(x => (x.Id, x.TenantId, x.PermissionId, x.AssignedBy, x.AssignedAt))
        );
    }

    private static Task<List<Permission>> SyncAsync(IdentityDbContext db) =>
        PermissionSeeder.SyncFromProvidersAsync(
            db,
            [new IdentityPermissionProvider()],
            NullLogger.Instance,
            CancellationToken.None,
            pruneOrphans: true
        );

    private static Permission Stored(string resource, string action, bool deleted = false) =>
        new()
        {
            Id = Guid.NewGuid(),
            Resource = resource,
            Action = action,
            RequiredModule = "Identity",
            IsSystem = true,
            IsActive = !deleted,
            IsDeleted = deleted,
        };

    private static void AddGrants(IdentityDbContext db, Guid permissionId)
    {
        db.Set<RolePermission>()
            .Add(
                new RolePermission
                {
                    Id = Guid.NewGuid(),
                    RoleId = Guid.NewGuid(),
                    PermissionId = permissionId,
                    ScopeOverride = "own",
                    RecordScope = "own",
                    RestrictedFieldsJson = "[\"privateNote\"]",
                }
            );
        db.Set<TenantPermission>()
            .Add(
                new TenantPermission
                {
                    Id = Guid.NewGuid(),
                    TenantId = Guid.NewGuid(),
                    PermissionId = permissionId,
                    AssignedBy = Guid.NewGuid(),
                    AssignedAt = DateTime.UtcNow,
                }
            );
    }

    private static void AssertBlocked(IdentityDbContext db, Exception? error)
    {
        Assert.Contains(
            "permission ownership",
            Assert.IsType<InvalidOperationException>(error).Message
        );
        Assert.False(db.ChangeTracker.HasChanges());
    }
}

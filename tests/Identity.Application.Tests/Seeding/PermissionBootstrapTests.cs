using Core.Application.Abstractions.Seeding;
using Identity.Application.Abstractions;
using Identity.Application.Tests.TestSupport;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests.Seeding;

[Collection("SeedingEnvironment")]
public sealed class PermissionBootstrapTests
{
    [Theory]
    [InlineData("none")]
    [InlineData("unrelated")]
    [InlineData("missing-marker")]
    public async Task IncompleteBootstrapCannotPruneExistingRoleGrants(string catalog)
    {
        await using var db = IdentityTestDbContextFactory.Create(null);
        var identity = new IdentityPermissionProvider();
        await BootstrapAsync(db, identity);
        db.ChangeTracker.Clear();

        var action = catalog == "missing-marker" ? "assign_roles" : "view";
        var permission = await db
            .Permissions.IgnoreQueryFilters()
            .SingleAsync(p => p.Resource == "users" && p.Action == action);
        var grants = await RoleGrantsAsync(db, permission.Id);
        Assert.NotEmpty(grants);

        IModulePermissionProvider[] providers = catalog switch
        {
            "none" => [],
            "unrelated" => [UnrelatedProvider()],
            _ =>
            [
                new Provider(
                    identity.GetPermissions().Where(d => d.Code != "users.assign_roles").ToList(),
                    "Identity"
                ),
            ],
        };
        var error = await Record.ExceptionAsync(() => BootstrapAsync(db, providers));
        db.ChangeTracker.Clear();
        Assert.Equal(grants, await RoleGrantsAsync(db, permission.Id));
        Assert.False(
            await db.Permissions.IgnoreQueryFilters().AnyAsync(p => p.Resource == "other")
        );
        Assert.Contains(
            "permission ownership",
            Assert.IsType<InvalidOperationException>(error).Message
        );
    }

    [Fact]
    public async Task IncompleteAccountPairIsRejectedEvenOnFirstBootstrap()
    {
        await using var db = IdentityTestDbContextFactory.Create(null);
        var view = new IdentityPermissionProvider()
            .GetPermissions()
            .Single(d => d.Code == "users.view");
        var error = await Record.ExceptionAsync(() =>
            BootstrapAsync(db, new Provider([view], "Identity"))
        );
        Assert.Empty(await db.Permissions.IgnoreQueryFilters().ToListAsync());
        Assert.Contains(
            "permission ownership",
            Assert.IsType<InvalidOperationException>(error).Message
        );
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BootstrapWithoutAccountRowsRemainsRepeatable(bool includeOtherProvider)
    {
        await using var db = IdentityTestDbContextFactory.Create(null);
        IModulePermissionProvider[] providers = includeOtherProvider ? [UnrelatedProvider()] : [];
        await BootstrapAsync(db, providers);
        db.ChangeTracker.Clear();
        await BootstrapAsync(db, providers);
        Assert.Equal(
            includeOtherProvider ? 1 : 0,
            await db.Permissions.IgnoreQueryFilters().CountAsync()
        );
    }

    [Fact]
    public async Task IsolatedProviderSyncDoesNotRequireTheIdentityProvider()
    {
        await using var db = IdentityTestDbContextFactory.Create(null);
        await BootstrapAsync(db, new IdentityPermissionProvider());
        var permissions = await PermissionSeeder.SyncFromProvidersAsync(
            db,
            [UnrelatedProvider()],
            NullLogger.Instance,
            CancellationToken.None
        );
        Assert.Equal("other", Assert.Single(permissions).Resource);
    }

    private static async Task BootstrapAsync(
        IdentityDbContext db,
        params IModulePermissionProvider[] providers
    )
    {
        var services = new ServiceCollection();
        services.AddSingleton(db);
        var hasher = Substitute.For<IPasswordHasher>();
        hasher.Hash(Arg.Any<string>()).Returns("synthetic");
        services.AddSingleton(hasher);
        foreach (var provider in providers)
            services.AddSingleton(provider);
        await using var scope = services.BuildServiceProvider();
        var environment = Substitute.For<IHostEnvironment>();
        environment.EnvironmentName.Returns(Environments.Development);
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?> { ["SeedDatabase:Enabled"] = "true" }
            )
            .Build();

        await new DatabaseSeeder(
            scope,
            NullLogger<DatabaseSeeder>.Instance,
            environment,
            configuration
        ).ExecuteAsync(["--seed"]);
    }

    private static Task<List<Guid>> RoleGrantsAsync(IdentityDbContext db, Guid permissionId) =>
        db.Set<RolePermission>()
            .IgnoreQueryFilters()
            .Where(p => p.PermissionId == permissionId && !p.IsDeleted)
            .OrderBy(p => p.Id)
            .Select(p => p.Id)
            .ToListAsync();

    private static Provider UnrelatedProvider() =>
        new([
            new IdentityPermissionProvider().GetPermissions()[0] with
            {
                Resource = "other",
                RenamedFrom = null,
            },
        ]);

    private sealed class Provider(
        IReadOnlyList<PermissionDefinition> permissions,
        string module = "TestMod"
    ) : IModulePermissionProvider
    {
        public string ModuleName => module;

        public IReadOnlyList<PermissionDefinition> GetPermissions() => permissions;
    }
}

using Core.Application.Search;
using Core.Infrastructure.Database;
using Identity.Application.Tests.TestSupport;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence.Repositories;
using NSubstitute;

namespace Identity.Application.Tests.EntityLookup;

public sealed class IdentityUserLookupHierarchyRepositoryTests
{
    [Fact]
    public async Task Lookup_search_matches_mixed_case_names_and_emails()
    {
        var tenantId = Guid.NewGuid();
        await using var context = IdentityTestDbContextFactory.Create(
            tenantId,
            Guid.NewGuid().ToString("N")
        );

        var user = CreateUser(tenantId, "MixedCaseUser");
        user.FirstName = "MixedCase Given";
        user.Email = "Mixed.Case@Example.Test";
        context.CustomerAccounts.Add(user);
        await context.SaveChangesAsync();

        var repository = new CustomerAccountRepository(context);
        Guid[] accessibleTenants = [tenantId];

        var byName = await repository.GetLookupPagedAsync(
            1,
            10,
            "mixedcase",
            accessibleTenants,
            default
        );
        var byEmail = await repository.GetLookupPagedAsync(
            1,
            10,
            "mixed.case@example.test",
            accessibleTenants,
            default
        );

        Assert.Equal(1, byName.TotalCount);
        Assert.Equal(user.Id, Assert.Single(byName.Items).Id);
        Assert.Equal(1, byEmail.TotalCount);
        Assert.Equal(user.Id, Assert.Single(byEmail.Items).Id);
    }

    [Fact]
    public async Task Lookup_page_and_resolution_use_exact_authorized_hierarchy_scope()
    {
        var homeTenant = Guid.NewGuid();
        var childTenant = Guid.NewGuid();
        var siblingTenant = Guid.NewGuid();
        var databaseName = Guid.NewGuid().ToString("N");
        await using var context = IdentityTestDbContextFactory.Create(homeTenant, databaseName);

        var homeUser = CreateUser(homeTenant, "home needle");
        var childUser = CreateUser(childTenant, "child needle");
        var siblingUser = CreateUser(siblingTenant, "sibling needle");
        var deletedChildUser = CreateUser(childTenant, "deleted needle");
        deletedChildUser.IsDeleted = true;
        context.CustomerAccounts.AddRange(homeUser, childUser, siblingUser, deletedChildUser);
        await context.SaveChangesAsync();

        var repository = new CustomerAccountRepository(context);
        Guid[] authorizedTenants = [homeTenant, childTenant];

        var (items, totalCount) = await repository.GetLookupPagedAsync(
            1,
            100,
            "needle",
            authorizedTenants,
            default
        );
        var resolvedChild = await repository.GetLookupByIdAsync(
            childUser.Id,
            authorizedTenants,
            default
        );
        var rejectedSibling = await repository.GetLookupByIdAsync(
            siblingUser.Id,
            authorizedTenants,
            default
        );
        var rejectedDeleted = await repository.GetLookupByIdAsync(
            deletedChildUser.Id,
            authorizedTenants,
            default
        );

        Assert.Equal(2, totalCount);
        Assert.Equal(
            new[] { homeUser.Id, childUser.Id }.OrderBy(id => id),
            items.Select(user => user.Id).OrderBy(id => id)
        );
        Assert.NotNull(resolvedChild);
        Assert.Null(rejectedSibling);
        Assert.Null(rejectedDeleted);
    }

    [Fact]
    public async Task Admin_lookup_resolution_uses_exact_authorized_hierarchy_scope()
    {
        var homeTenant = Guid.NewGuid();
        var childTenant = Guid.NewGuid();
        var siblingTenant = Guid.NewGuid();
        await using var context = IdentityTestDbContextFactory.Create(
            homeTenant,
            Guid.NewGuid().ToString("N")
        );

        var childAdmin = CreateAdmin(childTenant, "child-admin");
        var siblingAdmin = CreateAdmin(siblingTenant, "sibling-admin");
        var platformAdmin = CreateAdmin(null, "platform-admin");
        var deletedChildAdmin = CreateAdmin(childTenant, "deleted-admin");
        deletedChildAdmin.IsDeleted = true;
        context.Users.AddRange(childAdmin, siblingAdmin, platformAdmin, deletedChildAdmin);
        await context.SaveChangesAsync();

        var repository = new UserRepository(
            context,
            Substitute.For<Core.Application.Abstractions.ICurrentUser>()
        );
        Guid[] authorizedTenants = [homeTenant, childTenant];

        var resolvedChild = await repository.GetLookupByIdAsync(
            childAdmin.Id,
            authorizedTenants,
            default
        );
        var rejectedSibling = await repository.GetLookupByIdAsync(
            siblingAdmin.Id,
            authorizedTenants,
            default
        );
        var rejectedPlatform = await repository.GetLookupByIdAsync(
            platformAdmin.Id,
            authorizedTenants,
            default
        );
        var rejectedDeleted = await repository.GetLookupByIdAsync(
            deletedChildAdmin.Id,
            authorizedTenants,
            default
        );

        Assert.NotNull(resolvedChild);
        Assert.Null(rejectedSibling);
        Assert.Null(rejectedPlatform);
        Assert.Null(rejectedDeleted);
    }

    [Fact]
    public async Task Admin_search_matches_mixed_case_names_and_emails()
    {
        var tenantId = Guid.NewGuid();
        await using var context = IdentityTestDbContextFactory.Create(
            tenantId,
            Guid.NewGuid().ToString("N")
        );

        var admin = CreateAdmin(tenantId, "MixedCase.Admin");
        admin.FirstName = "MixedCase Given";
        admin.Email = "Mixed.Case@Example.Test";
        context.Users.Add(admin);
        await context.SaveChangesAsync();

        var repository = new UserRepository(
            context,
            Substitute.For<Core.Application.Abstractions.ICurrentUser>()
        );
        Guid[] accessibleTenants = [tenantId];

        var byName = await repository.GetPagedAsync(
            1,
            10,
            "mixedcase",
            accessibleTenantIds: accessibleTenants
        );
        var byEmail = await repository.GetPagedAsync(
            1,
            10,
            "mixed.case@example.test",
            accessibleTenantIds: accessibleTenants
        );

        Assert.Equal(1, byName.TotalCount);
        Assert.Equal(admin.Id, Assert.Single(byName.Items).Id);
        Assert.Equal(1, byEmail.TotalCount);
        Assert.Equal(admin.Id, Assert.Single(byEmail.Items).Id);
    }

    [Fact]
    public async Task Identity_user_and_admin_lookup_match_unicode_and_ascii_email_domains()
    {
        Assert.True(
            ContactSearchNormalizer.TryNormalizeEmail("member@bücher.test", out var normalizedEmail)
        );
        var aliases = new[] { normalizedEmail.SearchKey, normalizedEmail.UnicodeSearchKey };
        var tenantId = Guid.NewGuid();
        await using var context = IdentityTestDbContextFactory.Create(
            tenantId,
            Guid.NewGuid().ToString("N")
        );

        var user = CreateUser(tenantId, "user-member");
        user.Email = "member@xn--bcher-kva.test";
        var admin = CreateAdmin(tenantId, "admin-member");
        admin.Email = "member@xn--bcher-kva.test";
        context.CustomerAccounts.Add(user);
        context.Users.Add(admin);
        await context.SaveChangesAsync();

        var customerAccountRepository = new CustomerAccountRepository(context);
        var adminRepository = new UserRepository(
            context,
            Substitute.For<Core.Application.Abstractions.ICurrentUser>()
        );
        Guid[] accessibleTenants = [tenantId];

        var userMatches = await customerAccountRepository.GetLookupPagedAsync(
            1,
            10,
            "member@bücher.test",
            accessibleTenants,
            default,
            aliases
        );
        var adminMatches = await adminRepository.GetPagedAsync(
            1,
            10,
            "member@bücher.test",
            accessibleTenantIds: accessibleTenants,
            emailSearchAliases: aliases
        );

        Assert.Equal(user.Id, Assert.Single(userMatches.Items).Id);
        Assert.Equal(admin.Id, Assert.Single(adminMatches.Items).Id);
    }

    private static CustomerAccount CreateUser(Guid tenantId, string username) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Username = username,
            PasswordHash = "test-hash",
            FirstName = username,
        };

    private static global::Identity.Domain.Entities.User CreateAdmin(Guid? tenantId, string username) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Username = username,
            Email = $"{username}@example.test",
            PasswordHash = "test-hash",
        };
}

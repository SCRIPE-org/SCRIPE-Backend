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

        var customerAccount = CreateCustomerAccount(tenantId, "MixedCaseUser");
        customerAccount.FirstName = "MixedCase Given";
        customerAccount.Email = "Mixed.Case@Example.Test";
        context.CustomerAccounts.Add(customerAccount);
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
        Assert.Equal(customerAccount.Id, Assert.Single(byName.Items).Id);
        Assert.Equal(1, byEmail.TotalCount);
        Assert.Equal(customerAccount.Id, Assert.Single(byEmail.Items).Id);
    }

    [Fact]
    public async Task Lookup_page_and_resolution_use_exact_authorized_hierarchy_scope()
    {
        var homeTenant = Guid.NewGuid();
        var childTenant = Guid.NewGuid();
        var siblingTenant = Guid.NewGuid();
        var databaseName = Guid.NewGuid().ToString("N");
        await using var context = IdentityTestDbContextFactory.Create(homeTenant, databaseName);

        var homeCustomerAccount = CreateCustomerAccount(homeTenant, "home needle");
        var childCustomerAccount = CreateCustomerAccount(childTenant, "child needle");
        var siblingCustomerAccount = CreateCustomerAccount(siblingTenant, "sibling needle");
        var deletedChildCustomerAccount = CreateCustomerAccount(childTenant, "deleted needle");
        deletedChildCustomerAccount.IsDeleted = true;
        context.CustomerAccounts.AddRange(
            homeCustomerAccount,
            childCustomerAccount,
            siblingCustomerAccount,
            deletedChildCustomerAccount
        );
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
            childCustomerAccount.Id,
            authorizedTenants,
            default
        );
        var rejectedSibling = await repository.GetLookupByIdAsync(
            siblingCustomerAccount.Id,
            authorizedTenants,
            default
        );
        var rejectedDeleted = await repository.GetLookupByIdAsync(
            deletedChildCustomerAccount.Id,
            authorizedTenants,
            default
        );

        Assert.Equal(2, totalCount);
        Assert.Equal(
            new[] { homeCustomerAccount.Id, childCustomerAccount.Id }.OrderBy(id => id),
            items.Select(customerAccount => customerAccount.Id).OrderBy(id => id)
        );
        Assert.NotNull(resolvedChild);
        Assert.Null(rejectedSibling);
        Assert.Null(rejectedDeleted);
    }

    [Fact]
    public async Task User_lookup_resolution_uses_exact_authorized_hierarchy_scope()
    {
        var homeTenant = Guid.NewGuid();
        var childTenant = Guid.NewGuid();
        var siblingTenant = Guid.NewGuid();
        await using var context = IdentityTestDbContextFactory.Create(
            homeTenant,
            Guid.NewGuid().ToString("N")
        );

        var childUser = CreateUser(childTenant, "child-user");
        var siblingUser = CreateUser(siblingTenant, "sibling-user");
        var platformUser = CreateUser(null, "platform-user");
        var deletedChildUser = CreateUser(childTenant, "deleted-user");
        deletedChildUser.IsDeleted = true;
        context.Users.AddRange(childUser, siblingUser, platformUser, deletedChildUser);
        await context.SaveChangesAsync();

        var repository = new UserRepository(
            context,
            Substitute.For<Core.Application.Abstractions.ICurrentUser>()
        );
        Guid[] authorizedTenants = [homeTenant, childTenant];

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
        var rejectedPlatform = await repository.GetLookupByIdAsync(
            platformUser.Id,
            authorizedTenants,
            default
        );
        var rejectedDeleted = await repository.GetLookupByIdAsync(
            deletedChildUser.Id,
            authorizedTenants,
            default
        );

        Assert.NotNull(resolvedChild);
        Assert.Null(rejectedSibling);
        Assert.Null(rejectedPlatform);
        Assert.Null(rejectedDeleted);
    }

    [Fact]
    public async Task User_search_matches_mixed_case_names_and_emails()
    {
        var tenantId = Guid.NewGuid();
        await using var context = IdentityTestDbContextFactory.Create(
            tenantId,
            Guid.NewGuid().ToString("N")
        );

        var operationalUser = CreateUser(tenantId, "MixedCase.User");
        operationalUser.FirstName = "MixedCase Given";
        operationalUser.Email = "Mixed.Case@Example.Test";
        context.Users.Add(operationalUser);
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
        Assert.Equal(operationalUser.Id, Assert.Single(byName.Items).Id);
        Assert.Equal(1, byEmail.TotalCount);
        Assert.Equal(operationalUser.Id, Assert.Single(byEmail.Items).Id);
    }

    [Fact]
    public async Task Identity_user_and_customer_account_lookup_match_unicode_and_ascii_email_domains()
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

        var customerAccount = CreateCustomerAccount(tenantId, "user-member");
        customerAccount.Email = "member@xn--bcher-kva.test";
        var operationalUser = CreateUser(tenantId, "operationalUser-member");
        operationalUser.Email = "member@xn--bcher-kva.test";
        context.CustomerAccounts.Add(customerAccount);
        context.Users.Add(operationalUser);
        await context.SaveChangesAsync();

        var customerAccountRepository = new CustomerAccountRepository(context);
        var userRepository = new UserRepository(
            context,
            Substitute.For<Core.Application.Abstractions.ICurrentUser>()
        );
        Guid[] accessibleTenants = [tenantId];

        var customerAccountMatches = await customerAccountRepository.GetLookupPagedAsync(
            1,
            10,
            "member@bücher.test",
            accessibleTenants,
            default,
            aliases
        );
        var userMatches = await userRepository.GetPagedAsync(
            1,
            10,
            "member@bücher.test",
            accessibleTenantIds: accessibleTenants,
            emailSearchAliases: aliases
        );

        Assert.Equal(customerAccount.Id, Assert.Single(customerAccountMatches.Items).Id);
        Assert.Equal(operationalUser.Id, Assert.Single(userMatches.Items).Id);
    }

    private static CustomerAccount CreateCustomerAccount(Guid tenantId, string username) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Username = username,
            PasswordHash = "test-hash",
            FirstName = username,
        };

    private static global::Identity.Domain.Entities.User CreateUser(
        Guid? tenantId,
        string username
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Username = username,
            Email = $"{username}@example.test",
            PasswordHash = "test-hash",
        };
}

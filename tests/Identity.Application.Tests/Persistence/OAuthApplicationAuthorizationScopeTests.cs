using Core.Application.Localization;
using Identity.Application.Queries.OAuthApplication;
using Identity.Application.Tests.TestSupport;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence.Repositories;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests.Persistence;

/// <summary>
/// Verifies the OIDC authorization lookup explicitly scopes tenant-owned clients while
/// still allowing platform-wide clients despite the ambient EF tenant filter.
/// </summary>
public sealed class OAuthApplicationAuthorizationScopeTests
{
    [Fact]
    public async Task GetByClientIdForAuthorizationAsync_AllowsGlobalAndMatchingTenantClients()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var tenantApp = CreateApplication("tenant-a-client", tenantA);
        var otherTenantApp = CreateApplication("tenant-b-client", tenantB);
        var platformApp = CreateApplication("platform-client", null);

        await using var context = IdentityTestDbContextFactory.Create(tenantA);
        context.Tenants.AddRange(CreateTenant(tenantA), CreateTenant(tenantB));
        context.OAuthApplications.AddRange(tenantApp, otherTenantApp, platformApp);
        await context.SaveChangesAsync();

        var repository = new OAuthApplicationRepository(context);

        Assert.Equal<Guid?>(
            tenantApp.Id,
            (await repository.GetByClientIdForAuthorizationAsync(tenantApp.ClientId, tenantA))?.Id
        );
        Assert.Equal<Guid?>(
            platformApp.Id,
            (await repository.GetByClientIdForAuthorizationAsync(platformApp.ClientId, tenantA))?.Id
        );
        Assert.Equal<Guid?>(
            platformApp.Id,
            (await repository.GetByClientIdForAuthorizationAsync(platformApp.ClientId, null))?.Id
        );
    }

    [Fact]
    public async Task GetByClientIdForAuthorizationAsync_DeniesOtherTenantAndPlatformCallers()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var tenantApp = CreateApplication("tenant-a-client", tenantA);

        await using var context = IdentityTestDbContextFactory.Create(tenantA);
        context.Tenants.AddRange(CreateTenant(tenantA), CreateTenant(tenantB));
        context.OAuthApplications.Add(tenantApp);
        await context.SaveChangesAsync();

        var repository = new OAuthApplicationRepository(context);

        Assert.Null(
            await repository.GetByClientIdForAuthorizationAsync(tenantApp.ClientId, tenantB)
        );
        Assert.Null(await repository.GetByClientIdForAuthorizationAsync(tenantApp.ClientId, null));
    }

    [Fact]
    public async Task GetByClientIdForAuthorizationAsync_DoesNotReturnSoftDeletedClients()
    {
        var tenantId = Guid.NewGuid();
        var deletedApp = CreateApplication("deleted-client", tenantId);
        deletedApp.IsDeleted = true;

        await using var context = IdentityTestDbContextFactory.Create(tenantId);
        context.Tenants.Add(CreateTenant(tenantId));
        context.OAuthApplications.Add(deletedApp);
        await context.SaveChangesAsync();

        var repository = new OAuthApplicationRepository(context);

        Assert.Null(
            await repository.GetByClientIdForAuthorizationAsync(deletedApp.ClientId, tenantId)
        );
    }

    [Fact]
    public async Task GetOAuthApplicationByClientIdQuery_FailsForAnotherTenantsClient()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var tenantApp = CreateApplication("tenant-a-client", tenantA);

        await using var context = IdentityTestDbContextFactory.Create(tenantA);
        context.Tenants.AddRange(CreateTenant(tenantA), CreateTenant(tenantB));
        context.OAuthApplications.Add(tenantApp);
        await context.SaveChangesAsync();

        var localizer = Substitute.For<ILocalizer>();
        localizer.NotFound("oauthApplication").Returns("OAuth application not found.");
        var handler = new GetOAuthApplicationByClientIdQueryHandler(
            new OAuthApplicationRepository(context),
            localizer
        );

        var result = await handler.Handle(
            new GetOAuthApplicationByClientIdQuery(tenantApp.ClientId, tenantB),
            CancellationToken.None
        );

        Assert.True(result.IsFailure);
    }

    private static OAuthApplication CreateApplication(string clientId, Guid? tenantId) =>
        new()
        {
            Id = Guid.NewGuid(),
            ClientId = clientId,
            DisplayName = clientId,
            TenantId = tenantId,
            RequireConsent = true,
        };

    private static Tenant CreateTenant(Guid id) =>
        new()
        {
            Id = id,
            Name = $"Tenant {id:N}",
            Code = id.ToString("N")[..12],
        };
}

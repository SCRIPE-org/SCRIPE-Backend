using System.Security.Claims;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Core.Infrastructure.Security;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Identity.Application.Tests.Auth;

/// <summary>
/// Regression tests verifying that <see cref="Identity.Infrastructure.DependencyInjection.ValidateAccountStatusAsync"/>
/// validates plugin-scoped bearer JWTs against active, unsuspended target <see cref="Tenant"/> rows
/// instead of attempting a nonexistent <c>Users</c> lookup with the plugin <c>installation_id</c>.
/// </summary>
public sealed class PluginBearerTokenAccountStatusTests
{
    [Fact]
    public async Task ValidateAccountStatus_PluginTokenForActiveTenant_SucceedsWithoutUsersRow()
    {
        var tenantId = Guid.NewGuid();
        var installationId = Guid.NewGuid();
        var pluginId = Guid.NewGuid();

        await using var db = CreateDb();
        db.Tenants.Add(
            new Tenant
            {
                Id = tenantId,
                Name = "Active Club",
                Code = "active-club",
                IsActive = true,
            }
        );
        await db.SaveChangesAsync();

        var principal = CreatePluginPrincipal(installationId, tenantId, pluginId);
        var context = CreateValidationContext(db, principal, "/plugin-api/v1/context/tenant");

        PluginTokenValidationGuard
            .IsRequestAllowed(principal, context.HttpContext.Request.Path, out _)
            .Should()
            .BeTrue();
        await Identity.Infrastructure.DependencyInjection.ValidateAccountStatusAsync(context);

        context.Result.Should().BeNull();
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    public async Task ValidateAccountStatus_PluginTokenForDisabledOrSuspendedOrDeletedTenant_FailsClosed(
        bool isActive,
        bool isSuspended,
        bool isDeleted
    )
    {
        var tenantId = Guid.NewGuid();
        await using var db = CreateDb();
        var tenant = new Tenant
        {
            Id = tenantId,
            Name = "Blocked Club",
            Code = "blocked-club",
            IsActive = isActive,
            IsSuspended = isSuspended,
        };
        if (isDeleted)
        {
            tenant.IsDeleted = true;
        }

        db.Tenants.Add(tenant);
        await db.SaveChangesAsync();

        var principal = CreatePluginPrincipal(Guid.NewGuid(), tenantId, Guid.NewGuid());
        var context = CreateValidationContext(db, principal, "/plugin-api/v1/data/bookings");

        await Identity.Infrastructure.DependencyInjection.ValidateAccountStatusAsync(context);

        context.Result.Should().NotBeNull();
        context.Result!.Failure.Should().NotBeNull();
        context.Result.Failure!.Message.Should().Contain("inactive");
    }

    [Fact]
    public async Task ValidateAccountStatus_PluginToken_WithNonexistentTenant_OrMismatchedTenantClaims_OrNonPluginPath_FailsClosed()
    {
        var tenantId = Guid.NewGuid();
        await using var db = CreateDb();

        var missingTenantCtx = CreateValidationContext(
            db,
            CreatePluginPrincipal(Guid.NewGuid(), tenantId, Guid.NewGuid()),
            "/plugin-api/v1/context/tenant"
        );
        await Identity.Infrastructure.DependencyInjection.ValidateAccountStatusAsync(
            missingTenantCtx
        );
        missingTenantCtx.Result.Should().NotBeNull();

        db.Tenants.Add(
            new Tenant
            {
                Id = tenantId,
                Name = "Live Club",
                Code = "live-club",
                IsActive = true,
            }
        );
        await db.SaveChangesAsync();

        var mismatchInstallationId = Guid.NewGuid();
        var conflictingClaimsPrincipal = new ClaimsPrincipal(
            new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, mismatchInstallationId.ToString()),
                    new Claim("operational_user", "false"),
                    new Claim("plugin_token", "true"),
                    new Claim("scope", "plugin-api"),
                    new Claim("tenantId", tenantId.ToString()),
                    new Claim("tenant_id", Guid.NewGuid().ToString()),
                    new Claim("installation_id", mismatchInstallationId.ToString()),
                    new Claim("plugin_id", Guid.NewGuid().ToString()),
                ],
                JwtBearerDefaults.AuthenticationScheme
            )
        );
        var mismatchCtx = CreateValidationContext(
            db,
            conflictingClaimsPrincipal,
            "/plugin-api/v1/context/tenant"
        );
        await Identity.Infrastructure.DependencyInjection.ValidateAccountStatusAsync(mismatchCtx);
        mismatchCtx.Result.Should().NotBeNull();
        mismatchCtx.Result!.Failure!.Message.Should().Contain("conflicting");

        var nonPluginPathCtx = CreateValidationContext(
            db,
            CreatePluginPrincipal(Guid.NewGuid(), tenantId, Guid.NewGuid()),
            "/api/v1/identity/users"
        );
        await Identity.Infrastructure.DependencyInjection.ValidateAccountStatusAsync(
            nonPluginPathCtx
        );
        nonPluginPathCtx.Result.Should().NotBeNull();
    }

    [Theory]
    [InlineData("matching", true)]
    [InlineData("missing", false)]
    [InlineData("empty", false)]
    [InlineData("different", false)]
    [InlineData("duplicate", false)]
    [InlineData("conflicting-alias", false)]
    public async Task CustomerRequiresCurrentTenant(string scenario, bool allowed)
    {
        var tenantId = Guid.NewGuid();
        var accountId = Guid.NewGuid();
        await using var db = CreateDb();
        db.Tenants.Add(
            new Tenant
            {
                Id = tenantId,
                Name = "Test club",
                Code = "test-club",
                IsActive = true,
            }
        );
        db.CustomerAccounts.Add(
            new CustomerAccount
            {
                Id = accountId,
                Username = "member",
                TenantId = tenantId,
                PasswordHash = "unused",
                IsActive = true,
            }
        );
        await db.SaveChangesAsync();

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, accountId.ToString()),
            new("principal_type", "customer_account"),
            new("operational_user", "false"),
        };
        var claimed = scenario switch
        {
            "empty" => Guid.Empty,
            "different" => Guid.NewGuid(),
            _ => tenantId,
        };
        if (scenario != "missing")
            claims.Add(new Claim("tenantId", claimed.ToString()));
        if (scenario == "duplicate")
            claims.Add(new Claim("tenantId", tenantId.ToString()));
        if (scenario == "conflicting-alias")
            claims.Add(new Claim("tenant_id", Guid.NewGuid().ToString()));

        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
        var context = CreateValidationContext(db, principal, "/api/v1/customer-accounts/current");
        await Identity.Infrastructure.DependencyInjection.ValidateAccountStatusAsync(context);

        (context.Result is null).Should().Be(allowed);
    }

    private static SqlServerIdentityDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseInMemoryDatabase($"PluginTokenStatus_{Guid.NewGuid():N}")
            .Options;
        var backgroundUser = Substitute.For<ICurrentUser>();
        return new SqlServerIdentityDbContext(options, new DatabaseOptions(), backgroundUser);
    }

    private static ClaimsPrincipal CreatePluginPrincipal(
        Guid installationId,
        Guid tenantId,
        Guid pluginId
    ) =>
        new(
            new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, installationId.ToString()),
                    new Claim("operational_user", "false"),
                    new Claim("plugin_token", "true"),
                    new Claim("scope", "plugin-api"),
                    new Claim("tenantId", tenantId.ToString()),
                    new Claim("tenant_id", tenantId.ToString()),
                    new Claim("installation_id", installationId.ToString()),
                    new Claim("plugin_id", pluginId.ToString()),
                ],
                JwtBearerDefaults.AuthenticationScheme
            )
        );

    private static TokenValidatedContext CreateValidationContext(
        IdentityDbContext dbContext,
        ClaimsPrincipal principal,
        string path
    )
    {
        var services = new ServiceCollection();
        services.AddSingleton(dbContext);
        var provider = services.BuildServiceProvider();

        var httpContext = new DefaultHttpContext { RequestServices = provider };
        httpContext.Request.Path = path;

        return new TokenValidatedContext(
            httpContext,
            new AuthenticationScheme(
                JwtBearerDefaults.AuthenticationScheme,
                null,
                typeof(JwtBearerHandler)
            ),
            new JwtBearerOptions()
        )
        {
            Principal = principal,
        };
    }
}

using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using API.Extensions;
using API.Middleware;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Constants;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Database;
using Core.Infrastructure.Services;
using Hangfire;
using Hangfire.Dashboard;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Integrations.Domain.Entities;
using Integrations.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace API.UnitTests.Security;

/// <summary>
/// Unit tests verifying fail-closed security remediation contracts across
/// <see cref="TenantContextMiddleware"/>, <see cref="FieldProjectionMiddleware"/>,
/// <see cref="ApiKeyUsageMiddleware"/>, and <see cref="HangfireDashboardAuthorizationFilter"/>.
/// </summary>
public sealed class AuthMiddlewareSecurityRemediationTests
{
    private readonly IIdEncryptionService _idEncryption = new IdEncryptionService(
        Options.Create(new IdEncryptionOptions())
    );

    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter
        ) => Messages.Add(formatter(state, exception));
    }

    // ═══════════════════════════════════════════════════════════════════════
    // 1. TenantContextMiddleware — Explicit Per-Target Drill-Down Grants
    // ═══════════════════════════════════════════════════════════════════════

    [Theory]
    [InlineData(DataScope.AllTenants)]
    [InlineData("all")]
    [InlineData("global")]
    public async Task TenantContextMiddleware_DeniesNonProtectedTenantlessUser_WhenOnlyWildcardScopeGrantExists(
        string wildcardScope
    )
    {
        var userId = Guid.NewGuid();
        var targetTenantId = Guid.NewGuid();

        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.IsActiveTenantAsync(targetTenantId, Arg.Any<CancellationToken>()).Returns(true);

        var scopeResolver = Substitute.For<IScopeGrantResolver>();
        scopeResolver
            .GetActiveGrantAsync(userId, "tenants.drill_down", Arg.Any<CancellationToken>())
            .Returns(new ActiveScopeGrant(wildcardScope, DateTime.UtcNow.AddHours(1)));

        var grantRepo = Substitute.For<IOperationalScopeGrantRepository>();
        grantRepo
            .HasActiveTenantContextGrantAsync(userId, targetTenantId, Arg.Any<CancellationToken>())
            .Returns(false);

        var services = new ServiceCollection()
            .AddSingleton(tenantRepo)
            .AddSingleton(scopeResolver)
            .AddSingleton(grantRepo)
            .BuildServiceProvider();

        var currentUser = CreatePlatformUser(
            userId,
            isSystemProtected: false,
            "tenants.drill_down"
        );
        var next = Substitute.For<Func<HttpContext, Task>>();
        var middleware = new TenantContextMiddleware(
            ctx => next(ctx),
            NullLogger<TenantContextMiddleware>.Instance
        );

        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Headers["X-Tenant-Context"] = _idEncryption.Encrypt(targetTenantId);

        await middleware.InvokeAsync(
            context,
            currentUser,
            _idEncryption,
            Substitute.For<ITenantHierarchyService>(),
            Substitute.For<ITenantContextGrantVerifier>()
        );

        context.Response.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
        await next.DidNotReceive().Invoke(Arg.Any<HttpContext>());
    }

    [Fact]
    public async Task TenantContextMiddleware_DeniesNonProtectedTenantlessUser_WhenOperationalGrantTargetsDifferentTenant()
    {
        var userId = Guid.NewGuid();
        var authorizedTenantId = Guid.NewGuid();
        var unauthorizedTargetTenantId = Guid.NewGuid();

        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .IsActiveTenantAsync(unauthorizedTargetTenantId, Arg.Any<CancellationToken>())
            .Returns(true);

        var grantRepo = Substitute.For<IOperationalScopeGrantRepository>();
        grantRepo
            .HasActiveTenantContextGrantAsync(
                userId,
                authorizedTenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        grantRepo
            .HasActiveTenantContextGrantAsync(
                userId,
                unauthorizedTargetTenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        var services = new ServiceCollection()
            .AddSingleton(tenantRepo)
            .AddSingleton(grantRepo)
            .BuildServiceProvider();

        var currentUser = CreatePlatformUser(
            userId,
            isSystemProtected: false,
            "tenants.drill_down"
        );
        var next = Substitute.For<Func<HttpContext, Task>>();
        var middleware = new TenantContextMiddleware(
            ctx => next(ctx),
            NullLogger<TenantContextMiddleware>.Instance
        );

        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Headers["X-Tenant-Context"] = _idEncryption.Encrypt(
            unauthorizedTargetTenantId
        );

        await middleware.InvokeAsync(
            context,
            currentUser,
            _idEncryption,
            Substitute.For<ITenantHierarchyService>(),
            Substitute.For<ITenantContextGrantVerifier>()
        );

        context.Response.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
        await next.DidNotReceive().Invoke(Arg.Any<HttpContext>());
    }

    [Fact]
    public async Task TenantContextMiddleware_AllowsNonProtectedTenantlessUser_WithExplicitTargetOperationalGrant()
    {
        var userId = Guid.NewGuid();
        var targetTenantId = Guid.NewGuid();

        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.IsActiveTenantAsync(targetTenantId, Arg.Any<CancellationToken>()).Returns(true);

        var grantRepo = Substitute.For<IOperationalScopeGrantRepository>();
        grantRepo
            .HasActiveTenantContextGrantAsync(userId, targetTenantId, Arg.Any<CancellationToken>())
            .Returns(true);

        var services = new ServiceCollection()
            .AddSingleton(tenantRepo)
            .AddSingleton(grantRepo)
            .BuildServiceProvider();

        var currentUser = CreatePlatformUser(
            userId,
            isSystemProtected: false,
            "tenants.drill_down"
        );
        var next = Substitute.For<Func<HttpContext, Task>>();
        var middleware = new TenantContextMiddleware(
            ctx => next(ctx),
            NullLogger<TenantContextMiddleware>.Instance
        );

        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Headers["X-Tenant-Context"] = _idEncryption.Encrypt(targetTenantId);

        await middleware.InvokeAsync(
            context,
            currentUser,
            _idEncryption,
            Substitute.For<ITenantHierarchyService>(),
            Substitute.For<ITenantContextGrantVerifier>()
        );

        await next.Received(1).Invoke(context);
        context.Items[TenantContextRequestItemKeys.ValidatedTenantId].Should().Be(targetTenantId);
        context
            .Items[TenantContextRequestItemKeys.ValidatedContextMode]
            .Should()
            .Be(TenantContextRequestItemKeys.DrillDownMode);
    }

    [Fact]
    public async Task TenantContextMiddleware_AllowsSystemProtectedUser_ViaGrantVerifier()
    {
        var userId = Guid.NewGuid();
        var targetTenantId = Guid.NewGuid();

        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.IsActiveTenantAsync(targetTenantId, Arg.Any<CancellationToken>()).Returns(true);

        var grantVerifier = Substitute.For<ITenantContextGrantVerifier>();
        grantVerifier
            .HasActiveGrantAsync(userId, targetTenantId, Arg.Any<CancellationToken>())
            .Returns(true);

        var services = new ServiceCollection().AddSingleton(tenantRepo).BuildServiceProvider();
        var currentUser = CreatePlatformUser(userId, isSystemProtected: true);
        var next = Substitute.For<Func<HttpContext, Task>>();
        var middleware = new TenantContextMiddleware(
            ctx => next(ctx),
            NullLogger<TenantContextMiddleware>.Instance
        );

        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Headers["X-Tenant-Context"] = _idEncryption.Encrypt(targetTenantId);

        await middleware.InvokeAsync(
            context,
            currentUser,
            _idEncryption,
            Substitute.For<ITenantHierarchyService>(),
            grantVerifier
        );

        await next.Received(1).Invoke(context);
        context.Items[TenantContextRequestItemKeys.ValidatedTenantId].Should().Be(targetTenantId);
    }

    // ═══════════════════════════════════════════════════════════════════════
    // 2. FieldProjectionMiddleware — Fail-Closed JSON Projection Error Containment
    // ═══════════════════════════════════════════════════════════════════════

    [Theory]
    [InlineData("{\"username\":\"alice\",\"twoFactorSecret\":\"TOP_SECRET_TOTP\"")]
    [InlineData("{\"username\":\"alice\",\"twoFactorSecret\":\"TOP_SECRET_TOTP\"} trailing-junk")]
    public async Task FieldProjectionMiddleware_FailsClosedWithSanitized500Error_WhenJsonIsMalformed(
        string malformedPayload
    )
    {
        var logger = new CapturingLogger<FieldProjectionMiddleware>();
        var env = Substitute.For<IHostEnvironment>();
        env.EnvironmentName.Returns(Environments.Production);

        var context = new DefaultHttpContext();
        context.Request.Path = "/api/v1/users";
        context.Response.Body = new MemoryStream();
        context.SetEndpoint(
            new Endpoint(
                requestDelegate: null,
                metadata: new EndpointMetadataCollection(
                    new PermissionRequiredAttribute("users.view")
                ),
                displayName: "Users.List"
            )
        );

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsSystemProtectedUser.Returns(false);
        currentUser.RestrictedFields.Returns(
            new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
            {
                ["users"] = ["twoFactorSecret"],
            }
        );

        var middleware = new FieldProjectionMiddleware(
            async ctx =>
            {
                ctx.Response.StatusCode = StatusCodes.Status200OK;
                ctx.Response.ContentType = "application/json; charset=utf-8";
                ctx.Response.Headers.ETag = "\"stale-etag\"";
                await ctx.Response.WriteAsync(malformedPayload);
            },
            logger,
            env
        );

        await middleware.InvokeAsync(context, currentUser);

        context.Response.StatusCode.Should().Be(StatusCodes.Status500InternalServerError);
        context.Response.ContentType.Should().Be("application/json");
        context.Response.Headers.ContainsKey("ETag").Should().BeFalse();

        context.Response.Body.Position = 0;
        var responseText = await new StreamReader(
            context.Response.Body,
            Encoding.UTF8
        ).ReadToEndAsync();

        responseText.Should().NotContain("TOP_SECRET_TOTP");
        responseText.Should().NotContain("alice");
        responseText.Should().NotContain("twoFactorSecret");
        responseText.Should().NotContain("trailing-junk");

        using var doc = JsonDocument.Parse(responseText);
        doc.RootElement.GetProperty("statusCode").GetInt32().Should().Be(500);
        doc.RootElement.GetProperty("errorCode").GetString().Should().Be(ErrorCodes.InternalError);
        doc.RootElement.GetProperty("message")
            .GetString()
            .Should()
            .Be("Response field security projection failed.");

        logger.Messages.Should().Contain(m => m.Contains("Failed closed"));
        logger.Messages.Should().NotContain(m => m.Contains("TOP_SECRET_TOTP"));
    }

    // ═══════════════════════════════════════════════════════════════════════
    // 3. ApiKeyUsageMiddleware — Creator Principal Binding, FLS & Scope Intersection
    // ═══════════════════════════════════════════════════════════════════════

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ApiKeyUsageMiddleware_RejectsUnboundApiKey_AndDoesNotCallNext(
        bool useEmptyGuid
    )
    {
        Guid? createdBy = useEmptyGuid ? Guid.Empty : null;
        var rawKey = "sc_live_unbound_key_test_1234567890";
        var (db, services, permCache) = await CreateApiKeyTestContextAsync(
            tenantId: Guid.NewGuid(),
            createdBy: createdBy,
            rawKey: rawKey,
            scopes: "crm.leads.view"
        );

        await using (db)
        {
            var nextCalled = false;
            var middleware = new ApiKeyUsageMiddleware(
                _ =>
                {
                    nextCalled = true;
                    return Task.CompletedTask;
                },
                services
            );

            var httpCtx = CreateApiKeyHttpContext(rawKey, services);
            await middleware.InvokeAsync(httpCtx);

            httpCtx.Response.StatusCode.Should().Be(StatusCodes.Status401Unauthorized);
            (httpCtx.User.Identity?.IsAuthenticated ?? false).Should().BeFalse();
            nextCalled.Should().BeFalse();
            permCache
                .DidNotReceive()
                .PrimeCache(
                    Arg.Any<Guid>(),
                    Arg.Any<IReadOnlyList<string>>(),
                    Arg.Any<IReadOnlyList<string>>(),
                    Arg.Any<IReadOnlyDictionary<string, List<string>>?>(),
                    Arg.Any<IReadOnlyDictionary<string, string>?>(),
                    Arg.Any<bool>()
                );
        }
    }

    [Fact]
    public async Task ApiKeyUsageMiddleware_RejectsCrossTenantOrInactiveCreatorUser()
    {
        var keyTenantId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        var creatorId = Guid.NewGuid();
        var rawKey = "sc_live_cross_tenant_creator_key";

        var crossTenantCreator = BuildCreatorUserGraph(
            creatorId,
            otherTenantId,
            isActive: true,
            isDeleted: false,
            isProtectedSuperUser: false,
            permCode: "crm.leads.view",
            scopeOverride: "own",
            restrictedFieldsJson: "[\"estimatedValue\"]"
        );

        var userRepo = Substitute.For<IUserRepository>();
        userRepo
            .GetWithRolesAsync(creatorId, Arg.Any<CancellationToken>())
            .Returns(crossTenantCreator);

        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.IsActiveTenantAsync(keyTenantId, Arg.Any<CancellationToken>()).Returns(true);
        var permRepo = Substitute.For<IPermissionRepository>();
        permRepo.GetPlatformOnlyCodesAsync(Arg.Any<CancellationToken>()).Returns([]);
        var (db, services, permCache) = await CreateApiKeyTestContextAsync(
            tenantId: keyTenantId,
            createdBy: creatorId,
            rawKey: rawKey,
            scopes: "crm.leads.view",
            configureServices: sc =>
            {
                sc.AddSingleton(userRepo);
                sc.AddSingleton(tenantRepo);
                sc.AddSingleton(Substitute.For<ITenantMembershipContextResolver>());
                sc.AddSingleton(permRepo);
                sc.AddSingleton<IUserSecurityService>(new UserSecurityService());
                sc.AddScoped<ICreatorSecurityAuthorityResolver, CreatorSecurityAuthorityResolver>();
            }
        );

        await using (db)
        {
            var nextCalled = false;
            var middleware = new ApiKeyUsageMiddleware(
                _ =>
                {
                    nextCalled = true;
                    return Task.CompletedTask;
                },
                services
            );

            var httpCtx = CreateApiKeyHttpContext(rawKey, services);
            await middleware.InvokeAsync(httpCtx);

            httpCtx.Response.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
            nextCalled.Should().BeFalse();

            // Inactive creator with matching tenant also fails closed with 401.
            var inactiveCreator = BuildCreatorUserGraph(
                creatorId,
                keyTenantId,
                isActive: false,
                isDeleted: false,
                isProtectedSuperUser: false,
                permCode: "crm.leads.view",
                scopeOverride: "own",
                restrictedFieldsJson: "[\"estimatedValue\"]"
            );
            userRepo
                .GetWithRolesAsync(creatorId, Arg.Any<CancellationToken>())
                .Returns(inactiveCreator);

            var inactiveCtx = CreateApiKeyHttpContext(rawKey, services);
            await middleware.InvokeAsync(inactiveCtx);

            inactiveCtx.Response.StatusCode.Should().Be(StatusCodes.Status401Unauthorized);
            nextCalled.Should().BeFalse();
        }
    }

    [Theory]
    [InlineData("*")]
    [InlineData("tenants.*")]
    [InlineData("system.manage_settings")]
    public async Task ApiKeyUsageMiddleware_RejectsWildcardOrPlatformOnlyScopes_WithoutCallingNext(
        string maliciousScopes
    )
    {
        var tenantId = Guid.NewGuid();
        var creatorId = Guid.NewGuid();
        var rawKey = "sc_live_wildcard_or_platform_scope";

        var authority = Substitute.For<ICreatorSecurityAuthorityResolver>();
        authority
            .ResolveForApiKeyAsync(tenantId, creatorId, Arg.Any<CancellationToken>())
            .Returns(
                new CreatorAuthorityResult(
                    CreatorAuthorityStatus.Authorized,
                    ["CRM_SALES_REP"],
                    ["crm.leads.view"],
                    new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase),
                    new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
                    ["system.manage_settings"]
                )
            );
        var (db, services, permCache) = await CreateApiKeyTestContextAsync(
            tenantId: tenantId,
            createdBy: creatorId,
            rawKey: rawKey,
            scopes: maliciousScopes,
            configureServices: sc => sc.AddSingleton(authority)
        );

        await using (db)
        {
            var nextCalled = false;
            var middleware = new ApiKeyUsageMiddleware(
                _ =>
                {
                    nextCalled = true;
                    return Task.CompletedTask;
                },
                services
            );

            var httpCtx = CreateApiKeyHttpContext(rawKey, services);
            await middleware.InvokeAsync(httpCtx);

            httpCtx.Response.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
            nextCalled.Should().BeFalse();
            permCache
                .DidNotReceive()
                .PrimeCache(
                    Arg.Any<Guid>(),
                    Arg.Any<IReadOnlyList<string>>(),
                    Arg.Any<IReadOnlyList<string>>(),
                    Arg.Any<IReadOnlyDictionary<string, List<string>>?>(),
                    Arg.Any<IReadOnlyDictionary<string, string>?>(),
                    Arg.Any<bool>()
                );
        }
    }

    [Fact]
    public async Task ApiKeyUsageMiddleware_PrimesAuthoritativeCreatorRolesFlsAndScopes_FromDbGraph()
    {
        var tenantId = Guid.NewGuid();
        var creatorId = Guid.NewGuid();
        var rawKey = "sc_live_authoritative_creator_binding";

        var creator = BuildCreatorUserGraph(
            creatorId,
            tenantId,
            isActive: true,
            isDeleted: false,
            isProtectedSuperUser: false,
            permCode: "crm.leads.view",
            scopeOverride: "own",
            restrictedFieldsJson: "[\"estimatedValue\",\"privateNotes\"]",
            extraGroupRestrictions: [("contacts", "[\"nationalId\"]")]
        );

        var userRepo = Substitute.For<IUserRepository>();
        userRepo.GetWithRolesAsync(creatorId, Arg.Any<CancellationToken>()).Returns(creator);

        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.IsActiveTenantAsync(tenantId, Arg.Any<CancellationToken>()).Returns(true);
        var permRepo = Substitute.For<IPermissionRepository>();
        permRepo
            .GetPlatformOnlyCodesAsync(Arg.Any<CancellationToken>())
            .Returns(["system.manage_settings"]);
        var (db, services, permCache) = await CreateApiKeyTestContextAsync(
            tenantId: tenantId,
            createdBy: creatorId,
            rawKey: rawKey,
            // Key attempts to ask for unheld finance.invoices.delete + PlatformOnly system.manage_settings
            scopes: "crm.leads.view, finance.invoices.delete, system.manage_settings",
            configureServices: sc =>
            {
                sc.AddSingleton(userRepo);
                sc.AddSingleton(tenantRepo);
                sc.AddSingleton(Substitute.For<ITenantMembershipContextResolver>());
                sc.AddSingleton(permRepo);
                sc.AddSingleton<IUserSecurityService>(new UserSecurityService());
                sc.AddScoped<ICreatorSecurityAuthorityResolver, CreatorSecurityAuthorityResolver>();
            }
        );

        await using (db)
        {
            var nextCalled = false;
            var middleware = new ApiKeyUsageMiddleware(
                ctx =>
                {
                    nextCalled = true;
                    ctx.Response.StatusCode = StatusCodes.Status200OK;
                    return Task.CompletedTask;
                },
                services
            );

            var httpCtx = CreateApiKeyHttpContext(rawKey, services);
            await middleware.InvokeAsync(httpCtx);

            nextCalled.Should().BeTrue();
            httpCtx.Response.StatusCode.Should().Be(StatusCodes.Status200OK);
            permCache.DidNotReceiveWithAnyArgs().PrimeCache(default, default!, default!);
            httpCtx.Items.TryGetValue(ApiKeyRequestItemKeys.EffectiveSecurityContext, out var stored)
                .Should()
                .BeTrue();
            var effective = Assert.IsType<ApiKeyEffectiveSecurityContext>(stored);
            effective.Roles.Contains("CRM_SALES_REP").Should().BeTrue();
            effective.Permissions.Should().BeEquivalentTo(["crm.leads.view"]);
            effective.RestrictedFields.ContainsKey("crm.leads").Should().BeTrue();
            effective.RestrictedFields["crm.leads"].Contains("estimatedValue").Should().BeTrue();
            effective.RestrictedFields["crm.leads"].Contains("privateNotes").Should().BeTrue();
            effective.RestrictedFields.ContainsKey("contacts").Should().BeTrue();
            effective.RestrictedFields["contacts"].Contains("nationalId").Should().BeTrue();
            effective.PermissionScopes["crm.leads.view"].Should().Be("own");
        }
    }

    [Fact]
    public async Task ApiKeyUsageMiddleware_StripsSuperUserRoles_AndCurrentUserServiceRejectsApiKeySuperUser()
    {
        var tenantId = Guid.NewGuid();
        var creatorId = Guid.NewGuid();
        var rawKey = "sc_live_super_user_creator_key";

        var creator = BuildCreatorUserGraph(
            creatorId,
            tenantId,
            isActive: true,
            isDeleted: false,
            isProtectedSuperUser: false,
            permCode: "branches.view",
            scopeOverride: null,
            restrictedFieldsJson: null
        );
        var superUserRole = new Role
        {
            Id = Guid.NewGuid(),
            NameEn = "Super User",
            NameAr = "مدير عام",
            Code = "SUPER_USER",
            Priority = 1,
            IsActive = true,
            IsDeleted = false,
        };
        var systemSuperUserRole = new Role
        {
            Id = Guid.NewGuid(),
            NameEn = "System Super User",
            NameAr = "مدير النظام العام",
            Code = "SYSTEM_SUPER_USER",
            Priority = 0,
            IsActive = true,
            IsDeleted = false,
        };
        creator.UserRoles.Add(
            new UserRole
            {
                Id = Guid.NewGuid(),
                UserId = creatorId,
                RoleId = superUserRole.Id,
                TenantId = tenantId,
                User = creator,
                Role = superUserRole,
                Tenant = creator.Tenant,
                IsActive = true,
                IsDeleted = false,
            }
        );
        creator.UserRoles.Add(
            new UserRole
            {
                Id = Guid.NewGuid(),
                UserId = creatorId,
                RoleId = systemSuperUserRole.Id,
                TenantId = tenantId,
                User = creator,
                Role = systemSuperUserRole,
                Tenant = creator.Tenant,
                IsActive = true,
                IsDeleted = false,
            }
        );

        var userRepo = Substitute.For<IUserRepository>();
        userRepo.GetWithRolesAsync(creatorId, Arg.Any<CancellationToken>()).Returns(creator);

        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.IsActiveTenantAsync(tenantId, Arg.Any<CancellationToken>()).Returns(true);
        var permRepo = Substitute.For<IPermissionRepository>();
        permRepo.GetPlatformOnlyCodesAsync(Arg.Any<CancellationToken>()).Returns([]);
        var (db, services, permCache) = await CreateApiKeyTestContextAsync(
            tenantId: tenantId,
            createdBy: creatorId,
            rawKey: rawKey,
            scopes: "branches.view",
            configureServices: sc =>
            {
                sc.AddSingleton(userRepo);
                sc.AddSingleton(tenantRepo);
                sc.AddSingleton(Substitute.For<ITenantMembershipContextResolver>());
                sc.AddSingleton(permRepo);
                sc.AddSingleton<IUserSecurityService>(new UserSecurityService());
                sc.AddScoped<ICreatorSecurityAuthorityResolver, CreatorSecurityAuthorityResolver>();
            }
        );

        await using (db)
        {
            var middleware = new ApiKeyUsageMiddleware(
                ctx =>
                {
                    ctx.Response.StatusCode = StatusCodes.Status200OK;
                    return Task.CompletedTask;
                },
                services
            );

            var httpCtx = CreateApiKeyHttpContext(rawKey, services);
            await middleware.InvokeAsync(httpCtx);

            httpCtx.Response.StatusCode.Should().Be(StatusCodes.Status200OK);
            permCache.DidNotReceiveWithAnyArgs().PrimeCache(default, default!, default!);
            httpCtx.Items.TryGetValue(ApiKeyRequestItemKeys.EffectiveSecurityContext, out var stored)
                .Should()
                .BeTrue();
            var effective = Assert.IsType<ApiKeyEffectiveSecurityContext>(stored);
            effective.Roles.Contains("CRM_SALES_REP").Should().BeTrue();
            effective.Roles.Any(role =>
                role.Equals("SUPER_USER", StringComparison.OrdinalIgnoreCase)
                || role.Equals("SYSTEM_SUPER_USER", StringComparison.OrdinalIgnoreCase)
            ).Should().BeFalse();
            effective.Permissions.Should().BeEquivalentTo(["branches.view"]);

            // Belt-and-braces: even if super-user roles were cached directly, CurrentUserService refuses IsSuperUser/IsSystemProtectedUser for API-key auth.
            var apiKeyId = Guid.NewGuid();
            var apiHttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(
                    new ClaimsIdentity(
                        [
                            new Claim(ClaimTypes.NameIdentifier, apiKeyId.ToString()),
                            new Claim("principal_type", "user"),
                            new Claim("operational_user", "true"),
                            new Claim("tenantId", tenantId.ToString()),
                            new Claim("auth_method", "api_key"),
                        ],
                        "ApiKeyAuthentication"
                    )
                ),
            };
            var accessor = Substitute.For<IHttpContextAccessor>();
            accessor.HttpContext.Returns(apiHttpContext);
            var spoofedPermCache = Substitute.For<IUserPermissionCache>();
            spoofedPermCache
                .TryGetCachedRoles(apiKeyId, out Arg.Any<IReadOnlyList<string>>())
                .Returns(call =>
                {
                    call[1] = new List<string> { "SUPER_USER", "SYSTEM_SUPER_USER" };
                    return true;
                });
            spoofedPermCache
                .TryGetCachedIsSystemProtectedUser(apiKeyId, out Arg.Any<bool>())
                .Returns(call =>
                {
                    call[1] = true;
                    return true;
                });

            var currentUserService = new CurrentUserService(
                accessor,
                NullLogger<CurrentUserService>.Instance,
                Substitute.For<IIdEncryptionService>(),
                spoofedPermCache
            );

            currentUserService.IsSuperUser.Should().BeFalse();
            currentUserService.IsSystemProtectedUser.Should().BeFalse();
        }
    }

    [Fact]
    public async Task ApiKeyUsageMiddleware_UsesAndDisposesPreAuthRlsElevation_AcrossCreatorAndPlatformLookups()
    {
        var tenantId = Guid.NewGuid();
        var creatorId = Guid.NewGuid();
        var rawKey = "sc_live_rls_preauth_scope_test";

        var elevation = Substitute.For<IRlsElevationScope>();
        var keyLookup = Substitute.For<IDisposable>();
        var authorityLookup = Substitute.For<IDisposable>();
        var dispatchLookup = Substitute.For<IDisposable>();
        elevation
            .Begin(RlsElevationReason.PreAuthLookup, "ApiKeyUsageMiddleware.VerifyDispatchGrant")
            .Returns(dispatchLookup);
        elevation
            .Begin(RlsElevationReason.PreAuthLookup, "ApiKeyUsageMiddleware.ResolveApiKeyByHash")
            .Returns(keyLookup);
        elevation
            .Begin(
                RlsElevationReason.PreAuthLookup,
                "CreatorSecurityAuthorityResolver.ResolveForApiKey"
            )
            .Returns(authorityLookup);
        elevation
            .Begin(RlsElevationReason.BackgroundJob, Arg.Any<string>())
            .Returns(_ => Substitute.For<IDisposable>());

        var creator = BuildCreatorUserGraph(
            creatorId,
            tenantId,
            isActive: true,
            isDeleted: false,
            isProtectedSuperUser: false,
            permCode: "crm.leads.view",
            scopeOverride: null,
            restrictedFieldsJson: null
        );
        var userRepo = Substitute.For<IUserRepository>();
        userRepo.GetWithRolesAsync(creatorId, Arg.Any<CancellationToken>()).Returns(creator);
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.IsActiveTenantAsync(tenantId, Arg.Any<CancellationToken>()).Returns(true);
        var permRepo = Substitute.For<IPermissionRepository>();
        permRepo.GetPlatformOnlyCodesAsync(Arg.Any<CancellationToken>()).Returns([]);

        var (db, services, permCache) = await CreateApiKeyTestContextAsync(
            tenantId: tenantId,
            createdBy: creatorId,
            rawKey: rawKey,
            scopes: "crm.leads.view",
            configureServices: sc =>
            {
                sc.AddSingleton(elevation);
                sc.AddSingleton(userRepo);
                sc.AddSingleton(tenantRepo);
                sc.AddSingleton(Substitute.For<ITenantMembershipContextResolver>());
                sc.AddSingleton(permRepo);
                sc.AddSingleton<IUserSecurityService>(new UserSecurityService());
                sc.AddScoped<ICreatorSecurityAuthorityResolver, CreatorSecurityAuthorityResolver>();
            }
        );

        await using (db)
        {
            var middleware = new ApiKeyUsageMiddleware(
                ctx =>
                {
                    dispatchLookup.Received(1).Dispose();
                    ctx.Response.StatusCode = StatusCodes.Status200OK;
                    return Task.CompletedTask;
                },
                services
            );

            var httpCtx = CreateApiKeyHttpContext(rawKey, services);
            await middleware.InvokeAsync(httpCtx);

            httpCtx.Response.StatusCode.Should().Be(StatusCodes.Status200OK);
            elevation
                .Received(1)
                .Begin(
                    RlsElevationReason.PreAuthLookup,
                    "ApiKeyUsageMiddleware.ResolveApiKeyByHash"
                );
            elevation
                .Received(1)
                .Begin(
                    RlsElevationReason.PreAuthLookup,
                    "CreatorSecurityAuthorityResolver.ResolveForApiKey"
                );
            elevation
                .Received(1)
                .Begin(RlsElevationReason.PreAuthLookup, "ApiKeyUsageMiddleware.VerifyDispatchGrant");
            keyLookup.Received(1).Dispose();
            authorityLookup.Received(1).Dispose();
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    // 4. HangfireDashboardAuthorizationFilter — Fail-Closed All Environments
    // ═══════════════════════════════════════════════════════════════════════

    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    public void HangfireDashboardAuthFilter_DeniesUnauthenticatedAndRoleClaimOnlyCallers_InAllEnvironments(
        string environmentName
    )
    {
        var filter = new HangfireDashboardAuthorizationFilter();

        // 1. Unauthenticated caller (previously bypassed in Development)
        var unauthCtx = CreateDashboardHttpContext(
            environmentName,
            authenticated: false,
            currentUser: null
        );
        filter.Authorize(CreateDashboardContext(unauthCtx)).Should().BeFalse();

        // 2. Role-claim "SuperUser" with missing ICurrentUser in DI
        var missingServiceCtx = CreateDashboardHttpContext(
            environmentName,
            authenticated: true,
            currentUser: null,
            rolesInClaims: ["SuperUser"]
        );
        filter.Authorize(CreateDashboardContext(missingServiceCtx)).Should().BeFalse();
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    public void HangfireDashboardAuthFilter_DeniesTenantScopedMembershipPatApiKeyAndUnprivilegedUsers(
        string environmentName
    )
    {
        var filter = new HangfireDashboardAuthorizationFilter();
        var tenantId = Guid.NewGuid();

        // Non-operational user even with permission mock
        var endUser = CreateDashboardCurrentUser(
            isOperationalUser: false,
            isProtected: false,
            permissions: ["observability.view"]
        );
        filter
            .Authorize(
                CreateDashboardContext(CreateDashboardHttpContext(environmentName, true, endUser))
            )
            .Should()
            .BeFalse();

        // Tenant-scoped user (ClaimTenantId != null)
        var tenantUser = CreateDashboardCurrentUser(
            isOperationalUser: true,
            isProtected: false,
            claimTenantId: tenantId,
            permissions: ["observability.view"]
        );
        filter
            .Authorize(
                CreateDashboardContext(
                    CreateDashboardHttpContext(environmentName, true, tenantUser)
                )
            )
            .Should()
            .BeFalse();

        // Platform user switched into tenant membership
        var membershipUser = CreateDashboardCurrentUser(
            isOperationalUser: true,
            isProtected: false,
            isMembershipContext: true,
            permissions: ["observability.view"]
        );
        filter
            .Authorize(
                CreateDashboardContext(
                    CreateDashboardHttpContext(environmentName, true, membershipUser)
                )
            )
            .Should()
            .BeFalse();

        // Platform user with active drill-down X-Tenant-Context
        var contextSwitchedUser = CreateDashboardCurrentUser(
            isOperationalUser: true,
            isProtected: true,
            contextTenantId: tenantId
        );
        filter
            .Authorize(
                CreateDashboardContext(
                    CreateDashboardHttpContext(environmentName, true, contextSwitchedUser)
                )
            )
            .Should()
            .BeFalse();

        // Personal Access Token & API key sessions
        var patUser = CreateDashboardCurrentUser(
            isOperationalUser: true,
            isProtected: false,
            isPat: true,
            permissions: ["observability.view"]
        );
        filter
            .Authorize(
                CreateDashboardContext(CreateDashboardHttpContext(environmentName, true, patUser))
            )
            .Should()
            .BeFalse();

        var apiKeyUser = CreateDashboardCurrentUser(
            isOperationalUser: true,
            isProtected: false,
            authMethodClaim: "api_key",
            permissions: ["observability.view"]
        );
        filter
            .Authorize(
                CreateDashboardContext(
                    CreateDashboardHttpContext(environmentName, true, apiKeyUser)
                )
            )
            .Should()
            .BeFalse();

        // Platform user with JWT role claim "SuperUser" but NO observability/settings permission & NOT protected
        var unprivilegedPlatformUser = CreateDashboardCurrentUser(
            isOperationalUser: true,
            isProtected: false,
            permissions: ["tenants.view"]
        );
        filter
            .Authorize(
                CreateDashboardContext(
                    CreateDashboardHttpContext(
                        environmentName,
                        true,
                        unprivilegedPlatformUser,
                        rolesInClaims: ["SuperUser"]
                    )
                )
            )
            .Should()
            .BeFalse();
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    public void HangfireDashboardAuthFilter_AllowsProtectedOrExplicitlyAuthorizedPlatformUser_EvenWithRolelessJwt(
        string environmentName
    )
    {
        var filter = new HangfireDashboardAuthorizationFilter();

        // Role-less JWT + System Protected User
        var protectedUser = CreateDashboardCurrentUser(
            isOperationalUser: true,
            isProtected: true,
            permissions: []
        );
        filter
            .Authorize(
                CreateDashboardContext(
                    CreateDashboardHttpContext(environmentName, true, protectedUser)
                )
            )
            .Should()
            .BeTrue();

        // Role-less JWT + Platform User with observability.view / system_settings.view / system.manage_settings
        foreach (
            var perm in new[]
            {
                "observability.view",
                "system_settings.view",
                "system.manage_settings",
            }
        )
        {
            var permittedUser = CreateDashboardCurrentUser(
                isOperationalUser: true,
                isProtected: false,
                permissions: [perm]
            );
            filter
                .Authorize(
                    CreateDashboardContext(
                        CreateDashboardHttpContext(environmentName, true, permittedUser)
                    )
                )
                .Should()
                .BeTrue();
        }
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    public void HangfireDashboardAuthFilter_EnforcesReadOnlyForViewOnlyPermissions_AndWriteOnlyForManagersOrProtectedUsers(
        string environmentName
    )
    {
        // Unauthenticated / tenant-bound / API-key callers stay read-only as defense-in-depth.
        HangfireDashboardAuthorizationFilter
            .IsReadOnly(
                CreateDashboardContext(
                    CreateDashboardHttpContext(environmentName, authenticated: false, null)
                )
            )
            .Should()
            .BeTrue();

        var tenantViewer = CreateDashboardCurrentUser(
            isOperationalUser: true,
            isProtected: false,
            claimTenantId: Guid.NewGuid(),
            permissions: ["system.manage_settings"]
        );
        HangfireDashboardAuthorizationFilter
            .IsReadOnly(
                CreateDashboardContext(
                    CreateDashboardHttpContext(environmentName, true, tenantViewer)
                )
            )
            .Should()
            .BeTrue();

        // View-only platform users can open the dashboard, but remain strictly read-only.
        foreach (var viewPerm in new[] { "observability.view", "system_settings.view" })
        {
            var viewOnlyUser = CreateDashboardCurrentUser(
                isOperationalUser: true,
                isProtected: false,
                permissions: [viewPerm]
            );
            HangfireDashboardAuthorizationFilter
                .IsReadOnly(
                    CreateDashboardContext(
                        CreateDashboardHttpContext(environmentName, true, viewOnlyUser)
                    )
                )
                .Should()
                .BeTrue();
        }

        // System protected users and explicit system.manage_settings holders get write access.
        var managerUser = CreateDashboardCurrentUser(
            isOperationalUser: true,
            isProtected: false,
            permissions: ["system.manage_settings"]
        );
        HangfireDashboardAuthorizationFilter
            .IsReadOnly(
                CreateDashboardContext(
                    CreateDashboardHttpContext(environmentName, true, managerUser)
                )
            )
            .Should()
            .BeFalse();

        var protectedUser = CreateDashboardCurrentUser(
            isOperationalUser: true,
            isProtected: true,
            permissions: []
        );
        HangfireDashboardAuthorizationFilter
            .IsReadOnly(
                CreateDashboardContext(
                    CreateDashboardHttpContext(environmentName, true, protectedUser)
                )
            )
            .Should()
            .BeFalse();
    }

    // ═══════════════════════════════════════════════════════════════════════
    // Helpers
    // ═══════════════════════════════════════════════════════════════════════

    private static ICurrentUser CreatePlatformUser(
        Guid userId,
        bool isSystemProtected,
        params string[] permissions
    )
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(userId);
        currentUser.IsAuthenticated.Returns(true);
        currentUser.IsOperationalUser.Returns(true);
        currentUser.ClaimTenantId.Returns((Guid?)null);
        currentUser.IsSystemProtectedUser.Returns(isSystemProtected);
        if (isSystemProtected)
        {
            currentUser.HasPermission(Arg.Any<string>()).Returns(true);
        }

        foreach (var perm in permissions)
        {
            currentUser.HasPermission(perm).Returns(true);
        }

        return currentUser;
    }

    private static async Task<(
        SqlServerIntegrationsDbContext Db,
        ServiceProvider Services,
        IUserPermissionCache PermCache
    )> CreateApiKeyTestContextAsync(
        Guid tenantId,
        Guid? createdBy,
        string rawKey,
        string scopes,
        Action<ServiceCollection>? configureServices = null
    )
    {
        var keyHash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(rawKey)));
        var dbOptions = new DbContextOptionsBuilder<SqlServerIntegrationsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;

        var ambientNullUser = Substitute.For<ICurrentUser>();
        ambientNullUser.TenantId.Returns((Guid?)null);
        ambientNullUser.Id.Returns(createdBy);

        var db = new SqlServerIntegrationsDbContext(
            dbOptions,
            new DatabaseOptions(),
            ambientNullUser
        );
        db.ApiKeys.Add(
            new ApiKey
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                CreatedBy = createdBy,
                Name = "Remediation Key",
                KeyHash = keyHash,
                Prefix = "sc_live",
                Scopes = scopes,
            }
        );
        await db.SaveChangesAsync();

        var serviceCollection = new ServiceCollection();
        serviceCollection.AddSingleton<IApiKeyCounterStore>(new InMemoryApiKeyCounterStore());
        serviceCollection.AddSingleton(Substitute.For<ICreatorSecurityAuthorityResolver>());
        configureServices?.Invoke(serviceCollection);

        var permCache = Substitute.For<IUserPermissionCache>();
        serviceCollection.AddSingleton<IntegrationsDbContext>(db);
        serviceCollection.AddSingleton(Substitute.For<ICacheService>());
        serviceCollection.AddSingleton(permCache);
        return (db, serviceCollection.BuildServiceProvider(), permCache);
    }

    private static DefaultHttpContext CreateApiKeyHttpContext(
        string rawKey,
        IServiceProvider services
    )
    {
        var httpCtx = new DefaultHttpContext { RequestServices = services };

        httpCtx.Request.Method = HttpMethods.Get;
        httpCtx.Request.Path = "/api/v1/crm/leads";
        httpCtx.Request.Headers["X-API-Key"] = rawKey;
        httpCtx.Connection.RemoteIpAddress = IPAddress.Parse("203.0.113.10");
        return httpCtx;
    }

    private static global::Identity.Domain.Entities.User BuildCreatorUserGraph(
        Guid creatorId,
        Guid tenantId,
        bool isActive,
        bool isDeleted,
        bool isProtectedSuperUser,
        string permCode,
        string? scopeOverride,
        string? restrictedFieldsJson,
        IReadOnlyCollection<(
            string PermissionCode,
            string RestrictedFieldsJson
        )>? extraGroupRestrictions = null
    )
    {
        var lastDot = permCode.LastIndexOf('.');
        var resource = lastDot > 0 ? permCode[..lastDot] : permCode;
        var action = lastDot > 0 ? permCode[(lastDot + 1)..] : "view";

        var permission = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = resource,
            Action = action,
            IsActive = true,
            IsDeleted = false,
            PlatformOnly = false,
        };

        var role = new Role
        {
            Id = Guid.NewGuid(),
            NameEn = "CRM Sales Rep",
            NameAr = "مندوب مبيعات",
            Code = "CRM_SALES_REP",
            Priority = 10,
            IsActive = true,
            IsDeleted = false,
        };

        var rolePermission = new RolePermission
        {
            Id = Guid.NewGuid(),
            RoleId = role.Id,
            PermissionId = permission.Id,
            ScopeOverride = scopeOverride,
            RestrictedFieldsJson = restrictedFieldsJson,
            Role = role,
            Permission = permission,
            IsActive = true,
            IsDeleted = false,
        };
        role.RolePermissions.Add(rolePermission);

        var tenant = new Tenant
        {
            Id = tenantId,
            Name = "Ahly Club",
            Code = "ahly",
            IsActive = true,
            IsDeleted = false,
            IsSuspended = false,
        };
        tenant.TenantPermissions.Add(
            new TenantPermission
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                PermissionId = permission.Id,
                Tenant = tenant,
                Permission = permission,
                IsActive = true,
                IsDeleted = false,
            }
        );

        var operationalUser = new global::Identity.Domain.Entities.User
        {
            Id = creatorId,
            Username = "crm.rep",
            Email = "crm.rep@ahly.test",
            PasswordHash = "hash",
            TenantId = isProtectedSuperUser ? null : tenantId,
            Tenant = isProtectedSuperUser ? null : tenant,
            IsActive = isActive,
            IsDeleted = isDeleted,
            IsProtected = isProtectedSuperUser,
            IsSuperUser = isProtectedSuperUser,
            GroupRestrictions = extraGroupRestrictions ?? [],
        };

        operationalUser.UserRoles.Add(
            new UserRole
            {
                Id = Guid.NewGuid(),
                UserId = creatorId,
                RoleId = role.Id,
                TenantId = isProtectedSuperUser ? null : tenantId,
                User = operationalUser,
                Role = role,
                Tenant = isProtectedSuperUser ? null : tenant,
                IsActive = true,
                IsDeleted = false,
            }
        );

        return operationalUser;
    }

    private static DefaultHttpContext CreateDashboardHttpContext(
        string environmentName,
        bool authenticated,
        ICurrentUser? currentUser,
        string[]? rolesInClaims = null
    )
    {
        var env = Substitute.For<IHostEnvironment>();
        env.EnvironmentName.Returns(environmentName);

        var sc = new ServiceCollection();
        sc.AddSingleton(env);
        if (currentUser is not null)
        {
            sc.AddSingleton(currentUser);
        }

        var context = new DefaultHttpContext { RequestServices = sc.BuildServiceProvider() };
        if (authenticated)
        {
            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
                new("principal_type", "user"),
                new("operational_user", "true"),
            };
            if (rolesInClaims is not null)
            {
                claims.AddRange(rolesInClaims.Select(r => new Claim(ClaimTypes.Role, r)));
            }

            context.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer"));
        }

        return context;
    }

    private static DashboardContext CreateDashboardContext(HttpContext httpContext) =>
        new AspNetCoreDashboardContext(
            Substitute.For<JobStorage>(),
            new DashboardOptions(),
            httpContext
        );

    private static ICurrentUser CreateDashboardCurrentUser(
        bool isOperationalUser,
        bool isProtected,
        Guid? claimTenantId = null,
        Guid? contextTenantId = null,
        bool isMembershipContext = false,
        bool isPat = false,
        string? authMethodClaim = null,
        params string[] permissions
    )
    {
        var user = Substitute.For<ICurrentUser>();
        user.Id.Returns(Guid.NewGuid());
        user.IsAuthenticated.Returns(true);
        user.IsOperationalUser.Returns(isOperationalUser);
        user.IsSystemProtectedUser.Returns(isProtected);
        user.ClaimTenantId.Returns(claimTenantId);
        user.ContextTenantId.Returns(contextTenantId);
        user.TenantId.Returns(contextTenantId ?? claimTenantId);
        user.IsMembershipContext.Returns(isMembershipContext);
        user.IsPersonalAccessToken.Returns(isPat);
        user.GetClaim("auth_method").Returns(authMethodClaim);
        foreach (var permission in permissions)
        {
            user.HasPermission(permission).Returns(true);
        }

        return user;
    }
}

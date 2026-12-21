using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Settings;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.Commands.CustomerAccount;
using Identity.Application.DTOs.Auth;
using Identity.Application.Options;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using AdminEntity = Identity.Domain.Entities.Admin;
using CustomerAccountEntity = Identity.Domain.Entities.CustomerAccount;
using MsOptions = Microsoft.Extensions.Options.Options;
using TenantEntity = Identity.Domain.Entities.Tenant;

namespace Identity.Application.Tests.Security;

/// <summary>
/// Regression and negative security tests for central authentication origin compatibility:
/// <list type="bullet">
///   <item><description>Supports <c>TenancySettings.GetEffectiveAuthBaseUrl()</c> / <c>AuthBaseUrl</c> (<c>https://auth.scripe.org</c>), <c>FrontendBaseUrl</c>, Dev-only <c>DevFrontendBaseUrl</c>, <c>admin.scripe.org</c>, and <c>scripe.admin.scripe.org</c> by exact scheme, host, port, and empty path/query.</description></item>
///   <item><description>Rejects non-default ports, HTTP downgrades, UserInfo/path/query/fragment/trailing-slash tricks, and malicious lookalike domains (such as <c>ahly.admin.evil.com</c>).</description></item>
///   <item><description>Never treats <c>AuthBaseUrl</c> as a bypass for tenant SSO policy (<c>SsoOnly</c>), target tenant membership, Workforce/Consumer isolation, WebAuthn checks, or post-MFA handoff isolation.</description></item>
/// </list>
/// </summary>
public sealed class CentralAuthOriginCompatibilityTests
{
    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid TenantB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid AdminAId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid PlatformAdminId = Guid.Parse(
        "22222222-2222-2222-2222-222222222222"
    );
    private static readonly Guid UserAId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    private static IHostEnvironment CreateEnvironment(string environmentName)
    {
        var env = Substitute.For<IHostEnvironment>();
        env.EnvironmentName.Returns(environmentName);
        return env;
    }

    private static ILocalizer CreateLocalizer()
    {
        var l = Substitute.For<ILocalizer>();
        l[Arg.Any<string>()].Returns(ci => ci.ArgAt<string>(0));
        l[Arg.Any<string>(), Arg.Any<object[]>()].Returns(ci => ci.ArgAt<string>(0));
        l.NotFound(Arg.Any<string>()).Returns(ci => $"{ci.ArgAt<string>(0)}.notFound");
        return l;
    }

    private static TenancySettings ProductionTenancy(
        string? authBaseUrl = "https://auth.scripe.org",
        string frontendBaseUrl = "https://admin.scripe.org",
        string platformDomain = "admin.scripe.org"
    ) =>
        new()
        {
            PlatformDomain = platformDomain,
            FrontendBaseUrl = frontendBaseUrl,
            DevFrontendBaseUrl = "http://localhost:3000",
            AuthBaseUrl = authBaseUrl,
        };

    private static TenantEntity MakeTenant(
        Guid id,
        string code,
        TenantAuthenticationMode authMode = TenantAuthenticationMode.Hybrid,
        bool allowBreakGlass = false
    ) =>
        new()
        {
            Id = id,
            Code = code,
            Name = code.ToUpperInvariant(),
            IsActive = true,
            IsDeleted = false,
            IsSuspended = false,
            Settings = new TenantSettings { TenantId = id, AuthenticationMode = authMode },
        };

    private static TenantDomain MakeVerifiedDomain(
        Guid tenantId,
        string tenantCode,
        string domain
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Domain = domain,
            Type = "custom",
            IsVerified = true,
            IsActive = true,
            IsDeleted = false,
            Tenant = MakeTenant(tenantId, tenantCode),
        };

    [Fact]
    public async Task AuthOriginPolicyEvaluator_AllowsExactCentralAuthBaseUrl_AndPreservesEffectiveFallback()
    {
        var repo = Substitute.For<ITenantDomainRepository>();
        var prodEvaluator = new AuthOriginPolicyEvaluator(
            repo,
            MsOptions.Create(ProductionTenancy()),
            hostEnvironment: CreateEnvironment(Environments.Production)
        );

        // Production login and refresh from https://auth.scripe.org succeed for platform & tenant admins
        (await prodEvaluator.ValidateAdminLoginOriginAsync("https://auth.scripe.org", null, null))
            .Should()
            .BeNull();
        (
            await prodEvaluator.ValidateAdminLoginOriginAsync(
                "https://auth.scripe.org",
                TenantA,
                "ahly"
            )
        )
            .Should()
            .BeNull();
        (
            await prodEvaluator.ValidateRefreshOriginAsync(
                "https://auth.scripe.org",
                TenantA,
                "ahly",
                isAdmin: true
            )
        )
            .Should()
            .BeNull();
        (
            await prodEvaluator.ValidateRefreshOriginAsync(
                "https://auth.scripe.org",
                TenantA,
                "ahly",
                isAdmin: false
            )
        )
            .Should()
            .BeNull();

        // Explicit https://admin.scripe.org and https://scripe.admin.scripe.org remain allowed for Admins
        (await prodEvaluator.ValidateAdminLoginOriginAsync("https://admin.scripe.org", null, null))
            .Should()
            .BeNull();
        (
            await prodEvaluator.ValidateAdminLoginOriginAsync(
                "https://scripe.admin.scripe.org",
                null,
                null
            )
        )
            .Should()
            .BeNull();

        // When AuthBaseUrl is unset, GetEffectiveAuthBaseUrl() uses configured custom HTTPS FrontendBaseUrl
        var fallbackEvaluator = new AuthOriginPolicyEvaluator(
            repo,
            MsOptions.Create(
                ProductionTenancy(
                    authBaseUrl: null,
                    frontendBaseUrl: "https://login-portal.scripe.org"
                )
            ),
            hostEnvironment: CreateEnvironment(Environments.Production)
        );
        (
            await fallbackEvaluator.ValidateAdminLoginOriginAsync(
                "https://login-portal.scripe.org",
                null,
                null
            )
        )
            .Should()
            .BeNull();
        (
            await fallbackEvaluator.ValidateAdminLoginOriginAsync(
                "https://auth.scripe.org",
                null,
                null
            )
        )
            .Should()
            .NotBeNull();
    }

    [Theory]
    [InlineData("https://auth.scripe.org:8443")]
    [InlineData("https://admin.scripe.org:8443")]
    [InlineData("https://scripe.admin.scripe.org:8443")]
    [InlineData("https://ahly.admin.scripe.org:8443")]
    [InlineData("https://portal.ahly.com:8443")]
    [InlineData("http://auth.scripe.org")]
    [InlineData("http://admin.scripe.org")]
    [InlineData("http://ahly.admin.scripe.org")]
    [InlineData("http://portal.ahly.com")]
    [InlineData("http://localhost:9999")]
    [InlineData("http://127.0.0.1:3000")]
    [InlineData("https://auth.scripe.org/login")]
    [InlineData("https://auth.scripe.org/")]
    [InlineData("https://auth.scripe.org?next=/")]
    [InlineData("https://auth.scripe.org#frag")]
    [InlineData("https://user@auth.scripe.org")]
    [InlineData("https://ahly.admin.scripe.org@evil.com")]
    [InlineData("https://ahly.admin.evil.com")]
    [InlineData("https://ahly.admin.scripe.org.evil.com")]
    [InlineData("https://evil.ahly.admin.scripe.org")]
    [InlineData("https://sub.auth.scripe.org")]
    [InlineData("https://auth.scripe.org.evil.com")]
    [InlineData("https://ahly.scripe.org")]
    [InlineData("null")]
    [InlineData("not-a-uri")]
    public async Task AuthOriginPolicyEvaluator_RejectsNonDefaultPortsHttpDowngradesPathsAndLookalikes(
        string hostileOrigin
    )
    {
        var repo = Substitute.For<ITenantDomainRepository>();
        repo.GetActiveVerifiedByDomainAsync("portal.ahly.com", Arg.Any<CancellationToken>())
            .Returns(MakeVerifiedDomain(TenantA, "ahly", "portal.ahly.com"));

        var evaluator = new AuthOriginPolicyEvaluator(
            repo,
            MsOptions.Create(ProductionTenancy()),
            hostEnvironment: CreateEnvironment(Environments.Production)
        );

        var err = await evaluator.ValidateAdminLoginOriginAsync(hostileOrigin, TenantA, "ahly");
        err.Should().NotBeNull();
        err!.Code.Should().Be("CROSS_TENANT_ORIGIN_FORBIDDEN");
    }

    [Fact]
    public async Task AuthOriginPolicyEvaluator_LoopbackOnlyAllowedInDevOnExactConfiguredOrigin_NeverInProduction()
    {
        var repo = Substitute.For<ITenantDomainRepository>();
        var tenancy = MsOptions.Create(ProductionTenancy());

        var prodEvaluator = new AuthOriginPolicyEvaluator(
            repo,
            tenancy,
            hostEnvironment: CreateEnvironment(Environments.Production)
        );
        (await prodEvaluator.ValidateAdminLoginOriginAsync("http://localhost:3000", null, null))
            .Should()
            .NotBeNull();

        var missingEnvEvaluator = new AuthOriginPolicyEvaluator(
            repo,
            tenancy,
            hostEnvironment: null
        );
        (
            await missingEnvEvaluator.ValidateAdminLoginOriginAsync(
                "http://localhost:3000",
                null,
                null
            )
        )
            .Should()
            .NotBeNull();

        var devEvaluator = new AuthOriginPolicyEvaluator(
            repo,
            tenancy,
            hostEnvironment: CreateEnvironment(Environments.Development)
        );
        (await devEvaluator.ValidateAdminLoginOriginAsync("http://localhost:3000", TenantA, "ahly"))
            .Should()
            .BeNull();
        (await devEvaluator.ValidateAdminLoginOriginAsync("http://localhost:4000", TenantA, "ahly"))
            .Should()
            .NotBeNull();
        (
            await devEvaluator.ValidateAdminLoginOriginAsync(
                "https://localhost:3000",
                TenantA,
                "ahly"
            )
        )
            .Should()
            .NotBeNull();

        // Misconfigured insecure non-loopback HTTP AuthBaseUrl or path-bearing AuthBaseUrl is ignored
        var misconfiguredEvaluator = new AuthOriginPolicyEvaluator(
            repo,
            MsOptions.Create(
                new TenancySettings
                {
                    PlatformDomain = "admin.scripe.org",
                    FrontendBaseUrl = "https://admin.scripe.org/bad-path",
                    DevFrontendBaseUrl = "http://not-loopback.local:3000",
                    AuthBaseUrl = "http://auth.scripe.org",
                }
            ),
            hostEnvironment: CreateEnvironment(Environments.Development)
        );
        (
            await misconfiguredEvaluator.ValidateAdminLoginOriginAsync(
                "http://auth.scripe.org",
                null,
                null
            )
        )
            .Should()
            .NotBeNull();
        (
            await misconfiguredEvaluator.ValidateAdminLoginOriginAsync(
                "http://not-loopback.local:3000",
                null,
                null
            )
        )
            .Should()
            .NotBeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task AuthOriginPolicyEvaluator_PermitsNullOrMissingOriginForNonBrowserCallers(
        string? missingOrigin
    )
    {
        var repo = Substitute.For<ITenantDomainRepository>();
        var evaluator = new AuthOriginPolicyEvaluator(
            repo,
            MsOptions.Create(ProductionTenancy()),
            hostEnvironment: CreateEnvironment(Environments.Production)
        );

        (await evaluator.ValidateAdminLoginOriginAsync(missingOrigin, TenantA, "ahly"))
            .Should()
            .BeNull();
        (await evaluator.ValidateCustomerAccountLoginOriginAsync(missingOrigin, TenantA, "ahly"))
            .Should()
            .BeNull();
        (await evaluator.ValidateRefreshOriginAsync(missingOrigin, TenantA, "ahly", isAdmin: false))
            .Should()
            .BeNull();
    }

    [Fact]
    public async Task AuthOriginPolicyEvaluator_NeverAllowsAuthBaseUrlToBypassTenantOwnershipWhenMisconfigured()
    {
        var repo = Substitute.For<ITenantDomainRepository>();
        repo.GetActiveVerifiedByDomainAsync("portal.bravo.com", Arg.Any<CancellationToken>())
            .Returns(MakeVerifiedDomain(TenantB, "bravo", "portal.bravo.com"));

        // Even if config mistakenly sets AuthBaseUrl/FrontendBaseUrl to another tenant's subdomain or
        // verified custom domain, tenant ownership checks run first and block cross-tenant use.
        var misconfigured = new AuthOriginPolicyEvaluator(
            repo,
            MsOptions.Create(
                new TenancySettings
                {
                    PlatformDomain = "admin.scripe.org",
                    FrontendBaseUrl = "https://bravo.admin.scripe.org",
                    AuthBaseUrl = "https://portal.bravo.com",
                }
            ),
            hostEnvironment: CreateEnvironment(Environments.Production)
        );

        (
            await misconfigured.ValidateAdminLoginOriginAsync(
                "https://bravo.admin.scripe.org",
                TenantA,
                "ahly"
            )
        )
            .Should()
            .NotBeNull();
        (
            await misconfigured.ValidateAdminLoginOriginAsync(
                "https://portal.bravo.com",
                TenantA,
                "ahly"
            )
        )
            .Should()
            .NotBeNull();
        (await misconfigured.ValidateAdminLoginOriginAsync("https://portal.bravo.com", null, null))
            .Should()
            .NotBeNull();
    }

    [Fact]
    public async Task AuthOriginPolicyEvaluator_EnforcesConfiguredPlatformDomainSuffixExactly()
    {
        var repo = Substitute.For<ITenantDomainRepository>();
        var customPlatformEvaluator = new AuthOriginPolicyEvaluator(
            repo,
            MsOptions.Create(
                ProductionTenancy(
                    authBaseUrl: "https://auth.custom-cloud.example",
                    frontendBaseUrl: "https://admin.custom-cloud.example",
                    platformDomain: "custom-cloud.example"
                )
            ),
            hostEnvironment: CreateEnvironment(Environments.Production)
        );

        (
            await customPlatformEvaluator.ValidateAdminLoginOriginAsync(
                "https://ahly.admin.custom-cloud.example",
                TenantA,
                "ahly"
            )
        )
            .Should()
            .BeNull();
        (
            await customPlatformEvaluator.ValidateAdminLoginOriginAsync(
                "https://scripe.admin.custom-cloud.example",
                null,
                null
            )
        )
            .Should()
            .BeNull();
        (
            await customPlatformEvaluator.ValidateAdminLoginOriginAsync(
                "https://ahly.admin.scripe.org",
                TenantA,
                "ahly"
            )
        )
            .Should()
            .NotBeNull();
        (
            await customPlatformEvaluator.ValidateAdminLoginOriginAsync(
                "https://admin.scripe.org",
                null,
                null
            )
        )
            .Should()
            .NotBeNull();
        (
            await customPlatformEvaluator.ValidateAdminLoginOriginAsync(
                "https://scripe.admin.scripe.org",
                null,
                null
            )
        )
            .Should()
            .NotBeNull();
    }

    [Fact]
    public async Task WorkforceConsumerIsolation_RejectsConsumerOnAdminPortals_AndCrossPortalRefresh()
    {
        var repo = Substitute.For<ITenantDomainRepository>();
        repo.GetActiveVerifiedByDomainAsync("portal.ahly.com", Arg.Any<CancellationToken>())
            .Returns(MakeVerifiedDomain(TenantA, "ahly", "portal.ahly.com"));

        var evaluator = new AuthOriginPolicyEvaluator(
            repo,
            MsOptions.Create(ProductionTenancy()),
            hostEnvironment: CreateEnvironment(Environments.Production)
        );

        // Consumers (Users) cannot authenticate or refresh from Workforce/Platform Admin origins
        (
            await evaluator.ValidateCustomerAccountLoginOriginAsync(
                "https://admin.scripe.org",
                TenantA,
                "ahly"
            )
        )
            .ErrorCodeOrNull()
            .Should()
            .Be("CROSS_TENANT_ORIGIN_FORBIDDEN");
        (
            await evaluator.ValidateCustomerAccountLoginOriginAsync(
                "https://scripe.admin.scripe.org",
                TenantA,
                "ahly"
            )
        )
            .ErrorCodeOrNull()
            .Should()
            .Be("CROSS_TENANT_ORIGIN_FORBIDDEN");
        (
            await evaluator.ValidateRefreshOriginAsync(
                "https://admin.scripe.org",
                TenantA,
                "ahly",
                isAdmin: false
            )
        )
            .ErrorCodeOrNull()
            .Should()
            .Be("CROSS_TENANT_ORIGIN_FORBIDDEN");
        (
            await evaluator.ValidateRefreshOriginAsync(
                "https://auth.scripe.org",
                null,
                null,
                isAdmin: false
            )
        )
            .ErrorCodeOrNull()
            .Should()
            .Be("CROSS_TENANT_ORIGIN_FORBIDDEN");

        // Consumers CAN refresh/login from their tenant domain, verified custom domain, or AuthBaseUrl
        (
            await evaluator.ValidateCustomerAccountLoginOriginAsync(
                "https://ahly.admin.scripe.org",
                TenantA,
                "ahly"
            )
        )
            .Should()
            .BeNull();
        (
            await evaluator.ValidateCustomerAccountLoginOriginAsync(
                "https://portal.ahly.com",
                TenantA,
                "ahly"
            )
        )
            .Should()
            .BeNull();
        (
            await evaluator.ValidateCustomerAccountLoginOriginAsync(
                "https://auth.scripe.org",
                TenantA,
                "ahly"
            )
        )
            .Should()
            .BeNull();
    }

    [Fact]
    public async Task AdminLoginAndRefresh_ViaAuthBaseUrl_EnforcesSsoOnlyMembershipAndPortalIsolation()
    {
        var hasher = Substitute.For<IPasswordHasher>();
        hasher.Verify("Pass#1234", "hash").Returns(true);
        hasher
            .Verify(Arg.Any<string>(), ConstantTimePasswordVerificationHelper.DummyPasswordHash)
            .Returns(false);

        var domainRepo = Substitute.For<ITenantDomainRepository>();
        var evaluator = new AuthOriginPolicyEvaluator(
            domainRepo,
            MsOptions.Create(ProductionTenancy()),
            hostEnvironment: CreateEnvironment(Environments.Production)
        );

        var ssoTenant = MakeTenant(TenantA, "ahly", TenantAuthenticationMode.SsoOnly);
        var hybridTenant = MakeTenant(TenantB, "bravo", TenantAuthenticationMode.Hybrid);

        var ssoAdmin = new AdminEntity
        {
            Id = AdminAId,
            TenantId = TenantA,
            Tenant = ssoTenant,
            Username = "ahly.admin",
            Email = "ahly.admin@ahly.test",
            PasswordHash = "hash",
            IsActive = true,
            IsAccountActivated = true,
        };
        var hybridAdmin = new AdminEntity
        {
            Id = PlatformAdminId,
            TenantId = TenantB,
            Tenant = hybridTenant,
            Username = "bravo.admin",
            Email = "bravo.admin@bravo.test",
            PasswordHash = "hash",
            IsActive = true,
            IsAccountActivated = true,
        };

        var adminRepo = Substitute.For<IAdminRepository>();
        adminRepo
            .GetByIdentifierForLoginAsync("ahly.admin", TenantA, Arg.Any<CancellationToken>())
            .Returns(ssoAdmin);
        adminRepo
            .GetByIdentifierForLoginAsync("ahly.admin", TenantB, Arg.Any<CancellationToken>())
            .Returns((AdminEntity?)null);
        adminRepo
            .GetByIdentifierForLoginAsync("bravo.admin", TenantB, Arg.Any<CancellationToken>())
            .Returns(hybridAdmin);
        adminRepo
            .GetWithRolesAsync(hybridAdmin.Id, Arg.Any<CancellationToken>())
            .Returns(hybridAdmin);

        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt("enc-tenant-a").Returns(TenantA);
        enc.TryDecrypt("enc-tenant-b").Returns(TenantB);

        var securityPolicy = Substitute.For<ISecurityPolicyService>();
        securityPolicy
            .GetEffectiveTenantSettingsAsync(TenantA, Arg.Any<CancellationToken>())
            .Returns(ssoTenant.Settings);
        securityPolicy
            .GetEffectiveTenantSettingsAsync(TenantB, Arg.Any<CancellationToken>())
            .Returns(hybridTenant.Settings);

        var jwt = Substitute.For<IJwtService>();
        jwt.GenerateAdminToken(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<Guid?>(),
                Arg.Any<string?>(),
                Arg.Any<bool>(),
                Arg.Any<Guid?>(),
                Arg.Any<bool>(),
                Arg.Any<DateTimeOffset?>(),
                Arg.Any<int?>()
            )
            .Returns("jwt-ok");
        jwt.GenerateRefreshToken().Returns("rt-new");

        var adminSec = Substitute.For<IAdminSecurityService>();
        adminSec
            .ExtractTokenData(Arg.Any<AdminEntity>())
            .Returns(new TokenGenerationModel([], [], TenantB, null, [], [], false));

        var subProvider = Substitute.For<ISubscriptionStatusProvider>();
        subProvider
            .GetTenantSubscriptionInfoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new TenantSubscriptionInfo("Active", "Enterprise", null, null, 0));

        var mapper = Substitute.For<IMapper>();
        mapper
            .Map<Identity.Application.DTOs.Admin.AdminResponse>(Arg.Any<AdminEntity>())
            .Returns(
                new Identity.Application.DTOs.Admin.AdminResponse(
                    hybridAdmin.Id.ToString(),
                    hybridAdmin.Username,
                    null,
                    null,
                    null,
                    hybridAdmin.Email,
                    null,
                    true,
                    null,
                    DateTime.UtcNow,
                    null,
                    null,
                    [],
                    [],
                    TenantB.ToString(),
                    "BRAVO",
                    false,
                    false,
                    false,
                    false,
                    false,
                    null,
                    false,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    false,
                    0,
                    null
                )
            );

        var handler = new AdminLoginCommandHandler(
            adminRepo,
            Substitute.For<IRefreshTokenRepository>(),
            jwt,
            hasher,
            Substitute.For<IIdentityUnitOfWork>(),
            adminSec,
            Substitute.For<IAdminPermissionCache>(),
            enc,
            MsOptions.Create(new SecurityOptions()),
            Substitute.For<IAuditService>(),
            subProvider,
            Substitute.For<ITenantPasswordValidator>(),
            Substitute.For<IWorkspaceRepository>(),
            Substitute.For<IMenuItemRepository>(),
            Substitute.For<IRoleMenuItemRepository>(),
            CreateLocalizer(),
            mapper,
            NullLogger<AdminLoginCommandHandler>.Instance,
            Substitute.For<IEmailSender>(),
            Substitute.For<IAccountSetupService>(),
            securityPolicyService: securityPolicy,
            authOriginPolicyEvaluator: evaluator
        );

        // 1. AuthBaseUrl does NOT bypass SsoOnly policy
        var ssoRes = await handler.Handle(
            new AdminLoginCommand(
                "ahly.admin",
                "Pass#1234",
                TenantId: "enc-tenant-a",
                DeviceInfo: "Web",
                IpAddress: "127.0.0.1",
                RequestOrigin: "https://auth.scripe.org"
            ),
            CancellationToken.None
        );
        ssoRes.IsFailure.Should().BeTrue();
        ssoRes.Error.Code.Should().Be(TenantSsoPolicyHelper.SsoRequiredErrorCode);

        // 2. AuthBaseUrl does NOT allow cross-tenant login when admin is not a member of Tenant B
        var crossTenantRes = await handler.Handle(
            new AdminLoginCommand(
                "ahly.admin",
                "Pass#1234",
                TenantId: "enc-tenant-b",
                DeviceInfo: "Web",
                IpAddress: "127.0.0.1",
                RequestOrigin: "https://auth.scripe.org"
            ),
            CancellationToken.None
        );
        crossTenantRes.IsFailure.Should().BeTrue();
        crossTenantRes.Error.Code.Should().Be(ErrorCodes.InvalidCredentials);

        // 3. Valid Hybrid tenant admin logging in from https://auth.scripe.org succeeds
        var okRes = await handler.Handle(
            new AdminLoginCommand(
                "bravo.admin",
                "Pass#1234",
                TenantId: "enc-tenant-b",
                DeviceInfo: "Web",
                IpAddress: "127.0.0.1",
                RequestOrigin: "https://auth.scripe.org"
            ),
            CancellationToken.None
        );
        okRes.IsSuccess.Should().BeTrue();

        // 4. RefreshTokenHandler rejects User refresh token presented to admin portal endpoint
        var refreshRepo = Substitute.For<IRefreshTokenRepository>();
        refreshRepo
            .GetByTokenAsync("rt-user", Arg.Any<CancellationToken>())
            .Returns(
                new RefreshToken
                {
                    Id = Guid.NewGuid(),
                    CustomerAccountId = UserAId,
                    TenantId = TenantA,
                    Token = "rt-user",
                    CreatedAt = DateTime.UtcNow.AddMinutes(-5),
                    ExpiresAt = DateTime.UtcNow.AddHours(1),
                }
            );
        var revCache = Substitute.For<IAccountRevocationCache>();
        revCache
            .IsTokenRevokedAsync(Arg.Any<Guid>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(false);

        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        unitOfWork
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.ArgAt<Func<CancellationToken, Task<bool>>>(0)(ci.ArgAt<CancellationToken>(1))
            );

        var refreshHandler = new RefreshTokenCommandHandler(
            refreshRepo,
            adminRepo,
            Substitute.For<ICustomerAccountRepository>(),
            jwt,
            unitOfWork,
            adminSec,
            Substitute.For<IAdminPermissionCache>(),
            revCache,
            subProvider,
            CreateLocalizer(),
            mapper,
            authOriginPolicyEvaluator: evaluator
        );

        var crossPortalRefresh = await refreshHandler.Handle(
            new RefreshTokenCommand(
                "rt-user",
                "Browser",
                "127.0.0.1",
                RequestOrigin: "https://auth.scripe.org",
                ExpectedPrincipalType: "admin"
            ),
            CancellationToken.None
        );
        crossPortalRefresh.IsFailure.Should().BeTrue();
        crossPortalRefresh.Error.Code.Should().Be("CROSS_PORTAL_PRINCIPAL_MISMATCH");

        // Valid admin refresh token on https://auth.scripe.org succeeds
        refreshRepo
            .GetByTokenAsync("rt-admin", Arg.Any<CancellationToken>())
            .Returns(
                new RefreshToken
                {
                    Id = Guid.NewGuid(),
                    AdminId = hybridAdmin.Id,
                    TenantId = TenantB,
                    Token = "rt-admin",
                    CreatedAt = DateTime.UtcNow.AddMinutes(-5),
                    ExpiresAt = DateTime.UtcNow.AddHours(1),
                }
            );
        refreshRepo
            .TryRevokeAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var okRefresh = await refreshHandler.Handle(
            new RefreshTokenCommand(
                "rt-admin",
                "Browser",
                "127.0.0.1",
                RequestOrigin: "https://auth.scripe.org",
                ExpectedPrincipalType: "admin"
            ),
            CancellationToken.None
        );
        okRefresh.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Fido2AndPostMfaHandoff_AllowAuthBaseUrl_AndRejectLookalikeAndNonDefaultPortOrigins()
    {
        var domainRepo = Substitute.For<ITenantDomainRepository>();
        domainRepo
            .GetByDomainAsync("portal.ahly.com", Arg.Any<CancellationToken>())
            .Returns(MakeVerifiedDomain(TenantA, "ahly", "portal.ahly.com"));
        domainRepo
            .GetActiveVerifiedByDomainAsync("portal.ahly.com", Arg.Any<CancellationToken>())
            .Returns(MakeVerifiedDomain(TenantA, "ahly", "portal.ahly.com"));

        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .GetByIdWithSettingsReadOnlyAsync(TenantA, Arg.Any<CancellationToken>())
            .Returns(MakeTenant(TenantA, "ahly"));

        var fido2 = new Fido2PasskeyService(
            new ConfigurationBuilder().Build(),
            new HttpContextAccessor(),
            NullLogger<Fido2PasskeyService>.Instance,
            MsOptions.Create(
                new WebAuthnOptions
                {
                    RpId = "admin.scripe.org",
                    AllowedRpIds = ["admin.scripe.org", "scripe.org"],
                    Origin = "https://admin.scripe.org",
                    AllowedOrigins =
                    [
                        "https://admin.scripe.org",
                        "https://auth.scripe.org",
                        "https://scripe.admin.scripe.org",
                        "https://*.admin.scripe.org",
                        "https://portal.ahly.com",
                        "https://portal.unverified.com",
                    ],
                }
            ),
            CreateEnvironment(Environments.Production),
            domainRepo,
            tenantRepo,
            MsOptions.Create(ProductionTenancy())
        );

        await fido2.ValidateCeremonyOriginForTenantAsync("https://auth.scripe.org", TenantA);
        await fido2.ValidateCeremonyOriginForTenantAsync("https://ahly.admin.scripe.org", TenantA);
        await fido2.ValidateCeremonyOriginForTenantAsync("https://portal.ahly.com", TenantA);

        Func<Task> lookalikeAct = () =>
            fido2.ValidateCeremonyOriginForTenantAsync("https://ahly.admin.evil.com", TenantA);
        await lookalikeAct.Should().ThrowAsync<InvalidOperationException>();

        Func<Task> unknownAct = () =>
            fido2.ValidateCeremonyOriginForTenantAsync("https://evil.example", TenantA);
        await unknownAct.Should().ThrowAsync<InvalidOperationException>();

        Func<Task> unverifiedCustomAct = () =>
            fido2.ValidateCeremonyOriginForTenantAsync("https://portal.unverified.com", TenantA);
        await unverifiedCustomAct.Should().ThrowAsync<InvalidOperationException>();

        Func<Task> nonDefaultPortAct = () =>
            fido2.ValidateCeremonyOriginForTenantAsync("https://auth.scripe.org:8443", TenantA);
        await nonDefaultPortAct.Should().ThrowAsync<InvalidOperationException>();

        // PostMfaHandoffHelper enforces PlatformDomain suffix against lookalikes even when prefix matches
        var lookalikeHandoffErr = await PostMfaHandoffHelper.ValidateTenantOriginOwnershipAsync(
            new Uri("https://ahly.admin.evil.com"),
            TenantA,
            "ahly",
            domainRepo,
            CancellationToken.None,
            ProductionTenancy()
        );
        lookalikeHandoffErr.Should().NotBeNull();
        lookalikeHandoffErr!.Code.Should().Be("CROSS_TENANT_ORIGIN_FORBIDDEN");

        var validHandoff = await PostMfaHandoffHelper.ValidateTenantOriginOwnershipAsync(
            new Uri("https://ahly.admin.scripe.org"),
            TenantA,
            "ahly",
            domainRepo,
            CancellationToken.None,
            ProductionTenancy()
        );
        validHandoff.Should().BeNull();
    }
}

file static class ErrorTestExtensions
{
    public static string? ErrorCodeOrNull(this Error? error) => error?.Code;
}

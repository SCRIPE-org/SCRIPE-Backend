using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Tenant;
using Identity.Application.Queries.Tenant;
using Identity.Application.Validation;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using NSubstitute;
using TestCommon.Authorization;

namespace Identity.Application.Tests.Security;

/// <summary>
/// Governed authentication branding resolver parity, anti-draft-leak, unverified-host fail-closed,
/// and anti-CSS/XSS hardening tests for SCRIPE-827 (UX-DEC-07-C).
/// </summary>
public sealed class GovernedAuthBrandingHardeningTests
{
    private static ILocalizer CreateLocalizer()
    {
        var l = Substitute.For<ILocalizer>();
        l[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        l.NotFound(Arg.Any<string>()).Returns(ci => $"{ci.Arg<string>()} not found");
        return l;
    }

    [Fact]
    public async Task PublicAndAuthorizedResolvers_ShouldReturnIdenticalPublishedGovernedBranding_AndZeroDraftLeak()
    {
        var tenantId = Guid.NewGuid();
        var tenant = new Tenant
        {
            Id = tenantId,
            Name = "Al-Ahly Sporting Club",
            Code = "ahly",
            IsActive = true,
            IsDeleted = false,
            Settings = new TenantSettings
            {
                TenantId = tenantId,
                CompanyName = "Al-Ahly SC",
                LogoUrl = "https://cdn.ahly.example/logo-light.svg",
                FaviconUrl = "https://cdn.ahly.example/favicon.ico",
                PrimaryColor = "lime", // legacy token -> must normalize identically on BOTH paths
                SecondaryColor = "#111318",
                LoginHeadline = "Welcome to Al-Ahly Operations",
                LoginSubtitle = "Sign in to your authorized workspace",
                TermsOfServiceUrl = "https://ahly.example/terms",
                PrivacyPolicyUrl = "https://ahly.example/privacy",
                LoginBrandingJson =
                    """{"darkLogoUrl":"https://cdn.ahly.example/logo-dark.svg","themeMode":"dark"}""",
                DashboardThemeJson = """{"theme":"dark"}""",
                DraftBrandingJson =
                    """{"secretDraftHeadline":"UNPUBLISHED DRAFT","logoUrl":"https://draft.example/leak.png"}""",
                DraftAuthPagesBrandingJson =
                    """{"pages":{"login":{"overrides":{"headline":"DRAFT OVERRIDE"}}}}""",
                DraftDashboardThemeJson = """{"theme":"light"}""",
                SettingsVersion = 7,
                IsSafeMode = false,
            },
        };

        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.GetByIdWithSettingsAsync(tenantId, Arg.Any<CancellationToken>()).Returns(tenant);

        var domainRepo = Substitute.For<ITenantDomainRepository>();
        domainRepo
            .GetByDomainAsync("portal.ahly.example", Arg.Any<CancellationToken>())
            .Returns(
                new TenantDomain
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    Domain = "portal.ahly.example",
                    IsVerified = true,
                    IsActive = true,
                    IsDeleted = false,
                    Tenant = tenant,
                }
            );

        var customRepo = Substitute.For<ICustomizationRepository>();
        var secPolicy = Substitute.For<ISecurityPolicyService>();
        var enc = Substitute.For<IIdEncryptionService>();
        enc.Encrypt(tenantId).Returns("enc_ahly");

        var publicHandler = new ResolveTenantByDomainQueryHandler(
            tenantRepo,
            domainRepo,
            customRepo,
            secPolicy,
            enc,
            CreateLocalizer(),
            Substitute.For<IHostEnvironment>()
        );
        var authorizedHandler = new GetCurrentTenantBrandingQueryHandler(
            tenantRepo,
            customRepo,
            secPolicy,
            enc,
            new ConfigurationBuilder().Build(),
            FakeCurrentUser.Authenticated().ForTenant(tenantId).WithId(Guid.NewGuid())
        );

        var pubRes = await publicHandler.Handle(
            new ResolveTenantByDomainQuery("PORTAL.AHLY.EXAMPLE.", null),
            CancellationToken.None
        );
        var authRes = await authorizedHandler.Handle(
            new GetCurrentTenantBrandingQuery(),
            CancellationToken.None
        );

        pubRes.IsSuccess.Should().BeTrue();
        authRes.IsSuccess.Should().BeTrue();

        var pub = pubRes.Value!;
        var auth = authRes.Value!;

        // 1:1 published auth-branding field parity
        pub.DisplayName.Should().Be("Al-Ahly SC");
        auth.DisplayName.Should().Be(pub.DisplayName);
        pub.CompanyName.Should().Be(auth.CompanyName);
        pub.LogoUrl.Should().Be("https://cdn.ahly.example/logo-light.svg");
        auth.LogoUrl.Should().Be(pub.LogoUrl);
        pub.DarkLogoUrl.Should().Be("https://cdn.ahly.example/logo-dark.svg");
        auth.DarkLogoUrl.Should().Be(pub.DarkLogoUrl);
        pub.FaviconUrl.Should().Be(auth.FaviconUrl);
        pub.PrimaryColor.Should().Be("#84CC16");
        auth.PrimaryColor.Should().Be("#84CC16");
        pub.SecondaryColor.Should().Be("#111318");
        auth.SecondaryColor.Should().Be("#111318");
        pub.LoginHeadline.Should().Be(auth.LoginHeadline);
        pub.LoginSubtitle.Should().Be(auth.LoginSubtitle);
        pub.TermsOfServiceUrl.Should().Be("https://ahly.example/terms");
        auth.TermsOfServiceUrl.Should().Be(pub.TermsOfServiceUrl);
        pub.PrivacyPolicyUrl.Should().Be("https://ahly.example/privacy");
        auth.PrivacyPolicyUrl.Should().Be(pub.PrivacyPolicyUrl);
        pub.SettingsVersion.Should().Be(7);
        auth.SettingsVersion.Should().Be(7);
        pub.GovernedThemeMode.Should().Be("dark");
        auth.GovernedThemeMode.Should().Be("dark");
        pub.VerifiedDomain.Should().Be("portal.ahly.example");

        // Zero draft leak on BOTH resolvers
        pub.DraftBrandingJson.Should().BeNull();
        auth.DraftBrandingJson.Should().BeNull();
        (pub.LoginBrandingJson ?? string.Empty).Should().NotContain("UNPUBLISHED DRAFT");
        (auth.LoginBrandingJson ?? string.Empty).Should().NotContain("UNPUBLISHED DRAFT");
    }

    [Fact]
    public async Task PublicResolver_ShouldInheritParentTenantEffectiveSettings_WhenChildSettingsAreNull()
    {
        var childId = Guid.NewGuid();
        var childTenant = new Tenant
        {
            Id = childId,
            Name = "Branch Academy",
            Code = "branch",
            IsActive = true,
            Settings = null,
        };
        var inheritedSettings = new TenantSettings
        {
            TenantId = Guid.NewGuid(),
            CompanyName = "Parent Sports Group",
            LogoUrl = "https://cdn.parent.example/logo.svg",
            PrimaryColor = "#C6FF00",
            TermsOfServiceUrl = "https://parent.example/tos",
            SettingsVersion = 3,
        };

        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.GetByCodeAsync("branch", Arg.Any<CancellationToken>()).Returns(childTenant);
        tenantRepo
            .GetByIdWithSettingsAsync(childId, Arg.Any<CancellationToken>())
            .Returns(childTenant);

        var secPolicy = Substitute.For<ISecurityPolicyService>();
        secPolicy
            .GetEffectiveTenantSettingsAsync(childId, Arg.Any<CancellationToken>())
            .Returns(inheritedSettings);

        var enc = Substitute.For<IIdEncryptionService>();
        enc.Encrypt(childId).Returns("enc_child");

        var publicHandler = new ResolveTenantByDomainQueryHandler(
            tenantRepo,
            Substitute.For<ITenantDomainRepository>(),
            Substitute.For<ICustomizationRepository>(),
            secPolicy,
            enc,
            CreateLocalizer(),
            Substitute.For<IHostEnvironment>()
        );

        var res = await publicHandler.Handle(
            new ResolveTenantByDomainQuery(null, "branch"),
            CancellationToken.None
        );

        res.IsSuccess.Should().BeTrue();
        res.Value!.DisplayName.Should().Be("Parent Sports Group");
        res.Value.LogoUrl.Should().Be("https://cdn.parent.example/logo.svg");
        res.Value.PrimaryColor.Should().Be("#C6FF00");
        res.Value.TermsOfServiceUrl.Should().Be("https://parent.example/tos");
        res.Value.SettingsVersion.Should().Be(3);
        res.Value.VerifiedDomain.Should().BeNull();
    }

    [Fact]
    public async Task UnverifiedHost_ShouldFailClosed_AndPlatformFallbackShouldNeverLeakDrafts()
    {
        var tenantId = Guid.NewGuid();
        var tenant = new Tenant
        {
            Id = tenantId,
            Name = "Unverified Club",
            Code = "unv",
            IsActive = true,
            Settings = new TenantSettings { TenantId = tenantId, CompanyName = "Secret Club" },
        };

        var domainRepo = Substitute.For<ITenantDomainRepository>();
        domainRepo
            .GetByDomainAsync("unverified.club.example", Arg.Any<CancellationToken>())
            .Returns(
                new TenantDomain
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    Domain = "unverified.club.example",
                    IsVerified = false,
                    IsActive = true,
                    IsDeleted = false,
                    Tenant = tenant,
                }
            );

        var sysDefaults = new SystemSettings
        {
            DefaultCompanyName = "SCRIPE Platform",
            DefaultPrimaryColor = "lime",
            DefaultLogoUrl = "https://cdn.scripe.org/logo.svg",
            DraftBrandingJson = """{"secret":"draft-platform-leak"}""",
            SettingsVersion = 4,
        };
        var customRepo = Substitute.For<ICustomizationRepository>();
        customRepo.GetSystemSettingsAsync(Arg.Any<CancellationToken>()).Returns(sysDefaults);

        var handler = new ResolveTenantByDomainQueryHandler(
            Substitute.For<ITenantRepository>(),
            domainRepo,
            customRepo,
            Substitute.For<ISecurityPolicyService>(),
            Substitute.For<IIdEncryptionService>(),
            CreateLocalizer(),
            Substitute.For<IHostEnvironment>()
        );

        // 1. Unverified host fails closed (404)
        var unverifiedRes = await handler.Handle(
            new ResolveTenantByDomainQuery("unverified.club.example", null),
            CancellationToken.None
        );
        unverifiedRes.IsFailure.Should().BeTrue();
        unverifiedRes.Error.Code.Should().Be(ErrorCodes.NotFound);

        // 2. Platform base fallback returns canonical SCRIPE defaults with normalized color & zero draft leak
        var platformRes = await handler.Handle(
            new ResolveTenantByDomainQuery(null, null),
            CancellationToken.None
        );
        platformRes.IsSuccess.Should().BeTrue();
        platformRes.Value!.Mode.Should().Be("system");
        platformRes.Value.DisplayName.Should().Be("SCRIPE Platform");
        platformRes.Value.PrimaryColor.Should().Be("#84CC16");
        platformRes.Value.VerifiedDomain.Should().BeNull();
        platformRes.Value.DraftBrandingJson.Should().BeNull();
        platformRes.Value.SettingsVersion.Should().Be(4);
    }

    [Fact]
    public async Task PoisonedStoredBrandingAndDeletedTenant_ShouldFailClosedOnRead()
    {
        var tenantId = Guid.NewGuid();
        var poisonedTenant = new Tenant
        {
            Id = tenantId,
            Name = "Safe Fallback Club",
            Code = "poison",
            IsActive = true,
            Settings = new TenantSettings
            {
                TenantId = tenantId,
                CompanyName = "<script>alert(1)</script>",
                LogoUrl = "javascript:alert(1)",
                FaviconUrl = "data:text/html,<script>alert(1)</script>",
                TermsOfServiceUrl = "http://127.0.0.1/internal",
                PrivacyPolicyUrl = "javascript:void(0)",
                LoginHeadline = "<style>body{display:none}</style>",
                LoginBrandingJson =
                    """{"customCss":"body{background:url(javascript:alert(1))}","darkLogoUrl":"javascript:alert(2)"}""",
                DashboardThemeJson = """{"customCss":"@import url(evil.css)"}""",
                AuthPagesBrandingJson =
                    """{"pages":{"mfa":{"overrides":{"customCss":"body{color:red}"}}}}""",
            },
        };

        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.GetByCodeAsync("poison", Arg.Any<CancellationToken>()).Returns(poisonedTenant);
        tenantRepo
            .GetByIdWithSettingsAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(poisonedTenant);

        var enc = Substitute.For<IIdEncryptionService>();
        enc.Encrypt(tenantId).Returns("enc_poison");

        var publicHandler = new ResolveTenantByDomainQueryHandler(
            tenantRepo,
            Substitute.For<ITenantDomainRepository>(),
            Substitute.For<ICustomizationRepository>(),
            Substitute.For<ISecurityPolicyService>(),
            enc,
            CreateLocalizer(),
            Substitute.For<IHostEnvironment>()
        );
        var authorizedHandler = new GetCurrentTenantBrandingQueryHandler(
            tenantRepo,
            Substitute.For<ICustomizationRepository>(),
            Substitute.For<ISecurityPolicyService>(),
            enc,
            new ConfigurationBuilder().Build(),
            FakeCurrentUser.Authenticated().ForTenant(tenantId).WithId(Guid.NewGuid())
        );

        var pubRes = await publicHandler.Handle(
            new ResolveTenantByDomainQuery(null, "poison", "mfa"),
            CancellationToken.None
        );
        var authRes = await authorizedHandler.Handle(
            new GetCurrentTenantBrandingQuery(),
            CancellationToken.None
        );

        foreach (var dto in new[] { pubRes.Value!, authRes.Value! })
        {
            dto.CompanyName.Should().BeNull();
            dto.DisplayName.Should().Be("Safe Fallback Club");
            dto.LogoUrl.Should().BeNull();
            dto.DarkLogoUrl.Should().BeNull();
            dto.FaviconUrl.Should().BeNull();
            dto.TermsOfServiceUrl.Should().BeNull();
            dto.PrivacyPolicyUrl.Should().BeNull();
            dto.LoginHeadline.Should().BeNull();
            dto.LoginBrandingJson.Should().BeNull();
            dto.DashboardThemeJson.Should().BeNull();
            dto.AuthPagesBrandingJson.Should().BeNull();
            dto.GovernedThemeMode.Should().Be("system");
        }

        // Deleted/inactive tenant fails closed on authorized /branding
        poisonedTenant.IsActive = false;
        var inactiveAuthRes = await authorizedHandler.Handle(
            new GetCurrentTenantBrandingQuery(),
            CancellationToken.None
        );
        inactiveAuthRes.IsFailure.Should().BeTrue();
        inactiveAuthRes.Error.Code.Should().Be(ErrorCodes.NotFound);

        // Poisoned platform DefaultCompanyName and poisoned tenant.Name both fail closed to "SCRIPE"
        var poisonedSysRepo = Substitute.For<ICustomizationRepository>();
        poisonedSysRepo
            .GetSystemSettingsAsync(Arg.Any<CancellationToken>())
            .Returns(new SystemSettings { DefaultCompanyName = "<script>alert(1)</script>" });
        var poisonedSysPublic = await new ResolveTenantByDomainQueryHandler(
            tenantRepo,
            Substitute.For<ITenantDomainRepository>(),
            poisonedSysRepo,
            Substitute.For<ISecurityPolicyService>(),
            enc,
            CreateLocalizer(),
            Substitute.For<IHostEnvironment>()
        ).Handle(new ResolveTenantByDomainQuery(null, null), CancellationToken.None);
        poisonedSysPublic.IsSuccess.Should().BeTrue();
        poisonedSysPublic.Value!.CompanyName.Should().BeNull();
        poisonedSysPublic.Value.Name.Should().Be("SCRIPE");
        poisonedSysPublic.Value.DisplayName.Should().Be("SCRIPE");

        poisonedTenant.IsActive = true;
        poisonedTenant.Name = "<style>body{display:none}</style>";
        var poisonedNameRes = await publicHandler.Handle(
            new ResolveTenantByDomainQuery(null, "poison"),
            CancellationToken.None
        );
        poisonedNameRes.IsSuccess.Should().BeTrue();
        poisonedNameRes.Value!.Name.Should().Be("SCRIPE");
        poisonedNameRes.Value.DisplayName.Should().Be("SCRIPE");

        // Null nested pages/page values in AuthPagesBrandingJson must fall back to base LoginBrandingJson without throwing
        foreach (var nullPagesJson in new[] { """{"pages":null}""", """{"pages":{"mfa":null}}""" })
        {
            poisonedTenant.Name = "Safe Club";
            poisonedTenant.Settings!.LoginBrandingJson = """{"themeMode":"dark"}""";
            poisonedTenant.Settings.AuthPagesBrandingJson = nullPagesJson;
            var nullPagesRes = await publicHandler.Handle(
                new ResolveTenantByDomainQuery(null, "poison", "mfa"),
                CancellationToken.None
            );
            nullPagesRes.IsSuccess.Should().BeTrue();
            nullPagesRes.Value!.LoginBrandingJson.Should().Be("""{"themeMode":"dark"}""");
        }
    }

    [Fact]
    public void WriteValidatorsAndSanitizer_ShouldRejectArbitraryCssAndScriptPayloads()
    {
        var tenantValidator = new UpdateCurrentTenantSettingsCommandValidator();
        var sysValidator = new UpdateSystemSettingsCommandValidator();

        tenantValidator
            .Validate(
                new UpdateCurrentTenantSettingsCommand(
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    LogoUrl: "javascript:alert(1)",
                    PrimaryColor: null,
                    CompanyName: null,
                    SecondaryColor: null,
                    FaviconUrl: null,
                    LoginHeadline: "<style>body{display:none}</style>",
                    LoginSubtitle: null,
                    IdentityProviderMode: null
                )
            )
            .IsValid.Should()
            .BeFalse();

        sysValidator
            .Validate(
                new UpdateSystemSettingsCommand(
                    DefaultCompanyName: "<script>alert(1)</script>",
                    DefaultLogoUrl: "https://cdn.scripe.org/logo.svg"
                )
            )
            .IsValid.Should()
            .BeFalse();

        BrandingJsonSanitizer
            .ValidateAndSanitizeObjectJson(
                """{"customCss":"body{background:expression(alert(1))}"}""",
                "LoginBrandingJson"
            )
            .IsValid.Should()
            .BeFalse();

        BrandingJsonSanitizer
            .ValidateAndSanitizeObjectJson(
                """{"background":"url(javascript:alert(1))"}""",
                "LoginBrandingJson"
            )
            .IsValid.Should()
            .BeFalse();

        // Ordinary prose with CSS-like words must be accepted in display text fields
        tenantValidator
            .Validate(
                new UpdateCurrentTenantSettingsCommand(
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    LogoUrl: null,
                    PrimaryColor: null,
                    CompanyName: "Sports Behavior: Academy",
                    SecondaryColor: null,
                    FaviconUrl: null,
                    LoginHeadline: "Welcome to @page sign-in",
                    LoginSubtitle: "New login behavior: use your work account.",
                    IdentityProviderMode: null
                )
            )
            .IsValid.Should()
            .BeTrue();

        sysValidator
            .Validate(
                new UpdateSystemSettingsCommand(
                    DefaultCompanyName: "Sports Behavior: Platform",
                    DefaultLoginHeadline: "Welcome to @page sign-in",
                    DefaultLoginSubtitle: "New login behavior: use your work account."
                )
            )
            .IsValid.Should()
            .BeTrue();
    }

    [Fact]
    public async Task GovernedThemeMode_ShouldSkipBlankOrUnsupportedCandidates_AndPreserveExplicitDashboardPrecedence()
    {
        var tenantId = Guid.NewGuid();
        var tenant = new Tenant
        {
            Id = tenantId,
            Name = "Theme Precedence Club",
            Code = "themeclub",
            IsActive = true,
            Settings = new TenantSettings
            {
                TenantId = tenantId,
                CompanyName = "Sports Behavior: Academy",
                LoginSubtitle = "New login behavior: use your work account.",
                DashboardThemeJson = """{"theme":""}""",
                LoginBrandingJson = """{"themeMode":"dark"}""",
            },
        };

        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.GetByCodeAsync("themeclub", Arg.Any<CancellationToken>()).Returns(tenant);
        tenantRepo.GetByIdWithSettingsAsync(tenantId, Arg.Any<CancellationToken>()).Returns(tenant);

        var enc = Substitute.For<IIdEncryptionService>();
        enc.Encrypt(tenantId).Returns("enc_theme");

        var handler = new ResolveTenantByDomainQueryHandler(
            tenantRepo,
            Substitute.For<ITenantDomainRepository>(),
            Substitute.For<ICustomizationRepository>(),
            Substitute.For<ISecurityPolicyService>(),
            enc,
            CreateLocalizer(),
            Substitute.For<IHostEnvironment>()
        );

        // Blank dashboard theme falls back to valid login themeMode AND prose display text passes projector
        var blankDashRes = await handler.Handle(
            new ResolveTenantByDomainQuery(null, "themeclub"),
            CancellationToken.None
        );
        blankDashRes.IsSuccess.Should().BeTrue();
        blankDashRes.Value!.GovernedThemeMode.Should().Be("dark");
        blankDashRes.Value.CompanyName.Should().Be("Sports Behavior: Academy");
        blankDashRes.Value.LoginSubtitle.Should().Be("New login behavior: use your work account.");

        // Blank login themeMode falls back to valid defaultThemeMode
        tenant.Settings.DashboardThemeJson = null;
        tenant.Settings.LoginBrandingJson = """{"themeMode":"","defaultThemeMode":"light"}""";
        var blankLoginRes = await handler.Handle(
            new ResolveTenantByDomainQuery(null, "themeclub"),
            CancellationToken.None
        );
        blankLoginRes.IsSuccess.Should().BeTrue();
        blankLoginRes.Value!.GovernedThemeMode.Should().Be("light");

        // Explicit dashboard "system" preserves dashboard precedence over login "dark"
        tenant.Settings.DashboardThemeJson = """{"theme":"system"}""";
        tenant.Settings.LoginBrandingJson = """{"themeMode":"dark"}""";
        var explicitSystemRes = await handler.Handle(
            new ResolveTenantByDomainQuery(null, "themeclub"),
            CancellationToken.None
        );
        explicitSystemRes.IsSuccess.Should().BeTrue();
        explicitSystemRes.Value!.GovernedThemeMode.Should().Be("system");
    }

    [Fact]
    public async Task PublishedBrandingAndTheme_ShouldStripEmptyLegacyCustomCss_AndStillRejectNonEmptyCss()
    {
        var tenantId = Guid.NewGuid();
        var tenant = new Tenant
        {
            Id = tenantId,
            Name = "Legacy Club",
            Code = "legacyclub",
            IsActive = true,
            Settings = new TenantSettings
            {
                TenantId = tenantId,
                CompanyName = "Legacy Club",
                LoginBrandingJson = """{"headline":"Welcome","customCss":""}""",
                DashboardThemeJson = """{"colorTheme":"blue","customCss":"   "}""",
            },
        };

        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.GetByCodeAsync("legacyclub", Arg.Any<CancellationToken>()).Returns(tenant);
        tenantRepo.GetByIdWithSettingsAsync(tenantId, Arg.Any<CancellationToken>()).Returns(tenant);

        var enc = Substitute.For<IIdEncryptionService>();
        enc.Encrypt(tenantId).Returns("enc_legacy");

        var handler = new ResolveTenantByDomainQueryHandler(
            tenantRepo,
            Substitute.For<ITenantDomainRepository>(),
            Substitute.For<ICustomizationRepository>(),
            Substitute.For<ISecurityPolicyService>(),
            enc,
            CreateLocalizer(),
            Substitute.For<IHostEnvironment>()
        );

        var validRes = await handler.Handle(
            new ResolveTenantByDomainQuery(null, "legacyclub"),
            CancellationToken.None
        );
        validRes.IsSuccess.Should().BeTrue();
        validRes.Value!.LoginBrandingJson.Should().NotBeNull();
        validRes.Value.LoginBrandingJson.Should().Contain("Welcome");
        validRes.Value.LoginBrandingJson.Should().NotContain("customCss");
        validRes.Value.DashboardThemeJson.Should().NotBeNull();
        validRes.Value.DashboardThemeJson.Should().Contain("blue");
        validRes.Value.DashboardThemeJson.Should().NotContain("customCss");

        tenant.Settings.LoginBrandingJson =
            """{"headline":"Welcome","customCss":"body{color:red}"}""";
        tenant.Settings.DashboardThemeJson =
            """{"colorTheme":"blue","customCss":"body{color:red}"}""";

        var rejectedRes = await handler.Handle(
            new ResolveTenantByDomainQuery(null, "legacyclub"),
            CancellationToken.None
        );
        rejectedRes.IsSuccess.Should().BeTrue();
        rejectedRes.Value!.LoginBrandingJson.Should().BeNull();
        rejectedRes.Value.DashboardThemeJson.Should().BeNull();
    }
}

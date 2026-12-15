using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Services;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.Commands.IdentityProvider;
using Identity.Application.Commands.Tenant;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Identity.Application.Tests.SecurityAudit;

/// <summary>
/// Phase 2 OWASP Top 10 (A01, A02, A05, A07, A10) &amp; STRIDE Security Auditor regression suite.
/// Verifies cross-tenant isolation, drill-down scope guards, tenant self-edit quota/audit locks,
/// non-Dev fail-closed cryptographic certificate loading, workspace-selection fail-closed decrypt guards,
/// and SSRF / XSS URL injection blocking.
/// </summary>
public sealed class OwaspZeroTrustAuditRegressionTests
{
    [Fact]
    public void A01_IdentityProviderScope_ShouldRejectTenantTargetingAnotherTenant_AndAllowPlatformDrillDown()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();

        // 1. Tenant A admin attempting to target Tenant B via TargetTenantId -> denied
        var tenantAdmin = Substitute.For<ICurrentUser>();
        tenantAdmin.IsAuthenticated.Returns(true);
        tenantAdmin.IsAdmin.Returns(true);
        tenantAdmin.ClaimTenantId.Returns(tenantA);
        tenantAdmin.TenantId.Returns(tenantA);

        var spoofAttempt = IdentityProviderScope.Resolve(tenantAdmin, targetTenantId: tenantB);
        spoofAttempt.Allowed.Should().BeFalse();

        // 2. Platform Sovereign Admin (ClaimTenantId == null, IsSystemProtectedAdmin == true) even while X-Tenant-Context is active -> allowed to target Tenant B
        var platformAdmin = Substitute.For<ICurrentUser>();
        platformAdmin.IsAuthenticated.Returns(true);
        platformAdmin.IsAdmin.Returns(true);
        platformAdmin.IsSystemProtectedAdmin.Returns(true);
        platformAdmin.CanAccessTenant(tenantB).Returns(true);
        platformAdmin.ClaimTenantId.Returns((Guid?)null);
        platformAdmin.TenantId.Returns(tenantA);

        var platformTarget = IdentityProviderScope.Resolve(platformAdmin, targetTenantId: tenantB);
        platformTarget.Allowed.Should().BeTrue();
        platformTarget.TenantId.Should().Be(tenantB);

        // 3. Ownership check strictly isolates Tenant A, Tenant B, and Global (null) providers
        var tenantAIdp = new IdentityProvider { Id = Guid.NewGuid(), TenantId = tenantA };
        var globalIdp = new IdentityProvider { Id = Guid.NewGuid(), TenantId = null };

        IdentityProviderScope.OwnsProvider(tenantAIdp, tenantA).Should().BeTrue();
        IdentityProviderScope.OwnsProvider(tenantAIdp, tenantB).Should().BeFalse();
        IdentityProviderScope.OwnsProvider(tenantAIdp, null).Should().BeFalse();
        IdentityProviderScope.OwnsProvider(globalIdp, null).Should().BeTrue();
        IdentityProviderScope.OwnsProvider(globalIdp, tenantA).Should().BeFalse();
    }

    [Fact]
    public async Task A01_SEC07_UpdateTenantSettings_ShouldBlockTenantSelfAdminFromModifyingQuotasOrDisablingAudit()
    {
        var tenantId = Guid.NewGuid();
        var tenantRepo = Substitute.For<ITenantRepository>();
        var idEnc = Substitute.For<IIdEncryptionService>();
        var dataScope = Substitute.For<IDataScopeService>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var publisher = Substitute.For<IPublisher>();
        var currentUser = Substitute.For<ICurrentUser>();
        var loc = Substitute.For<ILocalizer>();

        idEnc.TryDecrypt("enc-tenant").Returns(tenantId);
        currentUser.Id.Returns(Guid.NewGuid());
        currentUser.IsAdmin.Returns(true);
        currentUser.ClaimTenantId.Returns(tenantId);
        currentUser.TenantId.Returns(tenantId);
        currentUser.HasPermission("tenants.update").Returns(true);
        currentUser.CanAccessTenant(tenantId).Returns(true);
        dataScope
            .GetAccessibleTenantIdsAsync("tenants.update", Arg.Any<CancellationToken>())
            .Returns(new List<Guid> { tenantId });

        var tenant = new Tenant
        {
            Id = tenantId,
            Code = "AHLY",
            Name = "Al-Ahly SC",
            Settings = new TenantSettings
            {
                TenantId = tenantId,
                MaxAdmins = 10,
                MaxRoles = 5,
                MaxSubTenants = 0,
                AuditEnabled = true,
                AuditRetentionDays = 90,
                IdentityProviderMode = "inherit",
            },
        };
        tenantRepo.GetByIdWithSettingsAsync(tenantId, Arg.Any<CancellationToken>()).Returns(tenant);

        var handler = new UpdateTenantSettingsCommandHandler(
            tenantRepo,
            idEnc,
            dataScope,
            uow,
            publisher,
            currentUser,
            loc
        );

        // Self-tenant admin trying to disable audit -> 403 Forbidden
        var disableAudit = await handler.Handle(
            new UpdateTenantSettingsCommand("enc-tenant", AuditEnabled: false),
            CancellationToken.None
        );
        disableAudit.IsFailure.Should().BeTrue();
        disableAudit.Error.Code.Should().Be(ErrorCodes.Forbidden);

        // Self-tenant admin trying to escalate MaxAdmins quota -> 403 Forbidden
        var raiseQuota = await handler.Handle(
            new UpdateTenantSettingsCommand("enc-tenant", MaxAdmins: 999),
            CancellationToken.None
        );
        raiseQuota.IsFailure.Should().BeTrue();
        raiseQuota.Error.Code.Should().Be(ErrorCodes.Forbidden);

        // Self-tenant admin trying to change IdentityProviderMode via general settings -> blocked (F-SEC-001)
        var legacyModeUpdate = await handler.Handle(
            new UpdateTenantSettingsCommand("enc-tenant", IdentityProviderMode: "custom"),
            CancellationToken.None
        );
        legacyModeUpdate.IsFailure.Should().BeTrue();
        legacyModeUpdate.Error.Code.Should().Be("Identity.SecurityPolicyMutationForbidden");

        // Self-tenant admin with tenant_security_policy.update using dedicated security-policy handler -> allowed
        currentUser.HasPermission("tenant_security_policy.update").Returns(true);
        currentUser.EffectiveTenantId.Returns(tenantId);
        dataScope
            .GetAccessibleTenantIdsAsync(
                "tenant_security_policy.update",
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<Guid> { tenantId });
        var secHandler = new UpdateTenantSecurityPolicyCommandHandler(
            tenantRepo,
            dataScope,
            uow,
            currentUser,
            loc
        );
        var updateMode = await secHandler.Handle(
            new UpdateTenantSecurityPolicyCommand(
                tenantId,
                IdentityProviderMode: "custom",
                RowVersion: tenant.Settings.RowVersion
            ),
            CancellationToken.None
        );
        updateMode.IsSuccess.Should().BeTrue();
        tenant.Settings.IdentityProviderMode.Should().Be("custom");
    }

    [Fact]
    public void A02_SecurityCertificateLoader_ShouldFailClosedOutsideDev_AndLoadConfiguredPkcs12()
    {
        var emptyConfig = new ConfigurationBuilder().AddInMemoryCollection().Build();

        var prodEnv = Substitute.For<IHostEnvironment>();
        prodEnv.EnvironmentName.Returns(Environments.Production);

        var stagingEnv = Substitute.For<IHostEnvironment>();
        stagingEnv.EnvironmentName.Returns(Environments.Staging);

        var devEnv = Substitute.For<IHostEnvironment>();
        devEnv.EnvironmentName.Returns(Environments.Development);

        var prodAct = () =>
            SecurityCertificateLoader.GetSamlSigningCertificate(emptyConfig, prodEnv);
        prodAct.Should().Throw<InvalidOperationException>();

        var stagingAct = () =>
            SecurityCertificateLoader.GetSamlSigningCertificate(emptyConfig, stagingEnv);
        stagingAct.Should().Throw<InvalidOperationException>();

        var devCert = SecurityCertificateLoader.GetSamlSigningCertificate(emptyConfig, devEnv);
        devCert.HasPrivateKey.Should().BeTrue();

        using var configuredCert = SecurityCertificateLoader.CreateSelfSigned(
            "CN=SCRIPE Prod Test"
        );
        var pfxB64 = Convert.ToBase64String(
            configuredCert.Export(X509ContentType.Pfx, "test-pass")
        );
        var configured = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    [SecurityCertificateLoader.SigningPfxKey] = pfxB64,
                    [SecurityCertificateLoader.SigningPasswordKey] = "test-pass",
                }
            )
            .Build();

        using var loaded = SecurityCertificateLoader.GetSamlSigningCertificate(configured, prodEnv);
        loaded.Thumbprint.Should().Be(configuredCert.Thumbprint);
        loaded.HasPrivateKey.Should().BeTrue();
    }

    [Fact]
    public async Task A07_CompleteOidcWorkspaceSelection_ShouldFailClosedOnInvalidEncryptedTenantId_NeverFallbackToPlatform()
    {
        var cache = new MemoryCacheService(
            new MemoryCache(new MemoryCacheOptions()),
            NullLogger<MemoryCacheService>.Instance
        );
        var platformAdminId = Guid.NewGuid();
        var tenantAdminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var idpId = Guid.NewGuid();

        await cache.SetAsync(
            $"auth:ext-ws-select:{Identity.Application.Abstractions.ExternalAuthTokenHash.Hash("tok-123")}",
            new SsoTempLoginData
            {
                Email = "admin@scripe.org",
                ProviderName = "okta",
                ProviderKey = "sub-123",
                ProviderId = "enc-idp",
                IdentityProviderId = idpId,
                AdminIds = [platformAdminId, tenantAdminId],
                TrustIdpMfa = true,
                MfaSatisfied = true,
            },
            TimeSpan.FromMinutes(15)
        );

        var idEnc = Substitute.For<IIdEncryptionService>();
        idEnc.TryDecrypt("tampered-ciphertext").Returns((Guid?)null);

        var adminRepo = Substitute.For<IAdminRepository>();
        var extLoginRepo = Substitute.For<IExternalLoginRepository>();
        var sessionSvc = Substitute.For<IExternalAdminSessionService>();
        var loc = Substitute.For<ILocalizer>();
        loc[Arg.Any<string>(), Arg.Any<object>()].Returns("invalid_id");

        var handler = new CompleteOidcWorkspaceSelectionCommandHandler(
            cache,
            idEnc,
            adminRepo,
            extLoginRepo,
            sessionSvc,
            loc
        );

        var result = await handler.Handle(
            new CompleteOidcWorkspaceSelectionCommand(
                "tok-123",
                "tampered-ciphertext",
                "127.0.0.1"
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await sessionSvc
            .DidNotReceiveWithAnyArgs()
            .CompleteLoginAsync(default, default!, default, default, default, default, default);
    }

    [Theory]
    [InlineData("http://idp.example.com/.well-known/openid-configuration")]
    [InlineData("https://127.0.0.1/.well-known/openid-configuration")]
    [InlineData("https://10.0.0.1/.well-known/openid-configuration")]
    [InlineData("https://192.168.1.1/.well-known/openid-configuration")]
    [InlineData("https://172.16.0.1/.well-known/openid-configuration")]
    [InlineData("https://169.254.169.254/latest/meta-data/")]
    [InlineData("https://[::1]/.well-known/openid-configuration")]
    [InlineData("https://metadata.google.internal/computeMetadata/v1/")]
    [InlineData("https://keycloak.internal/realms/master")]
    [InlineData("https://idp.localhost/authorize")]
    [InlineData("https://intranet/sso")]
    [InlineData("https://admin:secret@idp.example.com/authorize")]
    public async Task A10_IdpConnectionProbe_ShouldBlockNonHttps_Loopback_Rfc1918_Metadata_InternalHosts_AndUrlCredentials(
        string unsafeUrl
    )
    {
        var factory = Substitute.For<IHttpClientFactory>();
        var probe = new IdpConnectionProbe(
            factory,
            new IdpConnectionProbeOptions(AllowPrivateNetworks: false)
        );

        var res = await probe.GetAsync(unsafeUrl, CancellationToken.None);

        res.Reached.Should().BeFalse();
        res.Error.Should().NotBeNullOrWhiteSpace();
        factory.DidNotReceiveWithAnyArgs().CreateClient(default!);
    }

    [Fact]
    public void A05_SEC07_UpdateTenantSettingsValidator_ShouldRejectScriptUrls_InvalidIdpMode_AndWeakLockoutBounds()
    {
        var settingsValidator = new UpdateTenantSettingsCommandValidator();
        var policyValidator = new UpdateTenantSecurityPolicyCommandValidator();

        policyValidator
            .Validate(
                new UpdateTenantSecurityPolicyCommand(
                    Guid.NewGuid(),
                    IdentityProviderMode: "evil",
                    RowVersion: [1]
                )
            )
            .IsValid.Should()
            .BeFalse();
        policyValidator
            .Validate(
                new UpdateTenantSecurityPolicyCommand(
                    Guid.NewGuid(),
                    PasswordMinLength: 4,
                    RowVersion: [1]
                )
            )
            .IsValid.Should()
            .BeFalse();
        policyValidator
            .Validate(
                new UpdateTenantSecurityPolicyCommand(
                    Guid.NewGuid(),
                    LoginLockoutThreshold: 0,
                    RowVersion: [1]
                )
            )
            .IsValid.Should()
            .BeFalse();
        settingsValidator
            .Validate(new UpdateTenantSettingsCommand("enc-id", AuditRetentionDays: 7))
            .IsValid.Should()
            .BeFalse();
        settingsValidator
            .Validate(new UpdateTenantSettingsCommand("enc-id", LogoUrl: "javascript:alert(1)"))
            .IsValid.Should()
            .BeFalse();
        settingsValidator
            .Validate(
                new UpdateTenantSettingsCommand("enc-id", FaviconUrl: "data:text/html,<script>")
            )
            .IsValid.Should()
            .BeFalse();
        settingsValidator
            .Validate(
                new UpdateTenantSettingsCommand(
                    "enc-id",
                    TermsOfServiceUrl: "http://insecure.example.com/tos"
                )
            )
            .IsValid.Should()
            .BeFalse();

        settingsValidator
            .Validate(
                new UpdateTenantSettingsCommand(
                    "enc-id",
                    AuditRetentionDays: 90,
                    LogoUrl: "https://cdn.scripe.org/logo.png",
                    FaviconUrl: "tenant-logos/favicon.ico"
                )
            )
            .IsValid.Should()
            .BeTrue();
        policyValidator
            .Validate(
                new UpdateTenantSecurityPolicyCommand(
                    Guid.NewGuid(),
                    IdentityProviderMode: "custom",
                    PasswordMinLength: 12,
                    LoginLockoutThreshold: 5,
                    LoginLockoutMinutes: 15,
                    RowVersion: [1]
                )
            )
            .IsValid.Should()
            .BeTrue();
    }
}

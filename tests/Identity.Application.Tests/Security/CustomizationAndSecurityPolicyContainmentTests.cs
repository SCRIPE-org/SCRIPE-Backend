using System.Reflection;
using System.Security.Claims;
using System.Text.Json;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using Core.Infrastructure.RowLevelSecurity;
using Core.Infrastructure.Services;
using Identity.Application;
using Identity.Application.Abstractions;
using Identity.Application.Behaviors;
using Identity.Application.Commands.Auth;
using Identity.Application.Commands.DashboardPreset;
using Identity.Application.Commands.Menu;
using Identity.Application.Commands.Tenant;
using Identity.Application.Commands.Theme;
using Identity.Application.DTOs.Auth;
using Identity.Application.DTOs.Tenant;
using Identity.Application.Queries.DashboardPreset;
using Identity.Application.Queries.Tenant;
using Identity.Application.Services;
using Identity.Application.Validation;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NSubstitute;
using TestCommon.Authorization;
using Xunit;

namespace Identity.Application.Tests.Security;

/// <summary>
/// Negative security and containment regression suite for SCRIPE-805 covering:
/// split tenant security policies + optimistic concurrency (<c>F-SEC-001</c>/<c>F-SEC-013</c>),
/// CSS/XSS/JSON sanitization + validator length parity (<c>F-SEC-002</c>/<c>F-SEC-011</c>/<c>F-SEC-012</c>),
/// public branding draft strip + complete SafeMode bypass (<c>F-SEC-010</c>/<c>F-SEC-014</c>),
/// menu override tenant isolation + cycle detection (<c>F-SEC-003</c>),
/// admin override + dashboard preset hardening (<c>F-SEC-004</c>/<c>F-SEC-008</c>/<c>F-SEC-016</c>),
/// and non-SuperAdmin platform/public feature-gate safety (<c>F-BE-ARCH-05</c>).
/// </summary>
public sealed class CustomizationAndSecurityPolicyContainmentTests
{
    private static ILocalizer CreateLocalizer()
    {
        var loc = Substitute.For<ILocalizer>();
        loc[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        loc[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.Arg<string>());
        loc.NotFound(Arg.Any<string>()).Returns(ci => $"notFound:{ci.Arg<string>()}");
        loc.Entity(Arg.Any<string>()).Returns(ci => ci.Arg<string>());
        return loc;
    }

    private static IIdEncryptionService CreatePassthroughEncryption()
    {
        var enc = Substitute.For<IIdEncryptionService>();
        enc.Encrypt(Arg.Any<Guid>()).Returns(ci => ci.Arg<Guid>().ToString("N"));
        enc.TryDecrypt(Arg.Any<string>())
            .Returns(ci => Guid.TryParse(ci.Arg<string>(), out var g) ? g : null);
        return enc;
    }

    // ── F-SEC-001 & F-SEC-013: Split Security Policy & Optimistic Concurrency ──

    [Theory]
    [MemberData(nameof(SecurityPolicyWeakeningPayloads))]
    public async Task GeneralBrandingSettingsUpdate_ShouldBlockAllSecurityPolicyMutations(
        UpdateCurrentTenantSettingsCommand attackCommand
    )
    {
        var tenantId = Guid.NewGuid();
        var tenant = new Tenant
        {
            Id = tenantId,
            Code = "CLUB1",
            Name = "Club One",
            Settings = new TenantSettings
            {
                TenantId = tenantId,
                Require2FA = true,
                PasswordMinLength = 14,
                LoginLockoutThreshold = 3,
                AuthenticationMode = TenantAuthenticationMode.SsoOnly,
                VenueOperatorScopeMode = VenueOperatorScopeMode.Restricted,
            },
        };
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.GetByIdWithSettingsAsync(tenantId, Arg.Any<CancellationToken>()).Returns(tenant);
        tenantRepo
            .GetByIdAsync(tenantId, Arg.Any<string[]>(), Arg.Any<CancellationToken>())
            .Returns(tenant);
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var brandingAdmin = FakeCurrentUser
            .Authenticated()
            .WithId(Guid.NewGuid())
            .ForTenant(tenantId)
            .WithPermissions("tenant_settings.update");

        var handler = new UpdateCurrentTenantSettingsCommandHandler(
            tenantRepo,
            Substitute.For<ICustomizationRepository>(),
            brandingAdmin,
            uow,
            CreateLocalizer()
        );

        var result = await handler.Handle(attackCommand, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Identity.SecurityPolicyMutationForbidden");
        tenant.Settings.Require2FA.Should().BeTrue();
        tenant.Settings.PasswordMinLength.Should().Be(14);
        tenant.Settings.LoginLockoutThreshold.Should().Be(3);
        tenant.Settings.AuthenticationMode.Should().Be(TenantAuthenticationMode.SsoOnly);
        tenant.Settings.VenueOperatorScopeMode.Should().Be(VenueOperatorScopeMode.Restricted);
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    public static TheoryData<UpdateCurrentTenantSettingsCommand> SecurityPolicyWeakeningPayloads =>
        new()
        {
            new UpdateCurrentTenantSettingsCommand(Require2FA: false),
            new UpdateCurrentTenantSettingsCommand(PasswordMinLength: 8),
            new UpdateCurrentTenantSettingsCommand(PasswordRequireUppercase: false),
            new UpdateCurrentTenantSettingsCommand(PasswordRequireNumber: false),
            new UpdateCurrentTenantSettingsCommand(PasswordRequireSpecial: false),
            new UpdateCurrentTenantSettingsCommand(PasswordRequireLowercase: false),
            new UpdateCurrentTenantSettingsCommand(PasswordHistoryCount: 0),
            new UpdateCurrentTenantSettingsCommand(PasswordExpiryDays: 0),
            new UpdateCurrentTenantSettingsCommand(PasswordExpiryDays: 9999),
            new UpdateCurrentTenantSettingsCommand(CheckBreachedPasswords: false),
            new UpdateCurrentTenantSettingsCommand(LoginLockoutThreshold: 20),
            new UpdateCurrentTenantSettingsCommand(LoginLockoutMinutes: 1),
            new UpdateCurrentTenantSettingsCommand(IdentityProviderMode: "inherit"),
            new UpdateCurrentTenantSettingsCommand(
                AuthenticationMode: TenantAuthenticationMode.Hybrid
            ),
            new UpdateCurrentTenantSettingsCommand(AllowOwnerBreakGlassLocalLogin: true),
            new UpdateCurrentTenantSettingsCommand(
                VenueOperatorScopeMode: VenueOperatorScopeMode.TenantWide
            ),
        };

    [Fact]
    public async Task SecurityPolicyHandlers_ShouldRejectStaleRowVersionWith409_AndAdvanceOnSuccess()
    {
        var tenantId = Guid.NewGuid();
        var initialVersion = Guid.NewGuid().ToByteArray();
        var tenant = new Tenant
        {
            Id = tenantId,
            Code = "CLUB1",
            Name = "Club One",
            Settings = new TenantSettings { TenantId = tenantId, PasswordMinLength = 10 },
        };
        var currentRowVersion = tenant.Settings.RowVersion!;
        var staleRowVersion = new byte[] { 1, 2, 3, 4 };
        if (staleRowVersion.SequenceEqual(currentRowVersion))
            staleRowVersion[0] ^= 0xFF;

        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.GetByIdWithSettingsAsync(tenantId, Arg.Any<CancellationToken>()).Returns(tenant);
        tenantRepo
            .GetByIdAsync(tenantId, Arg.Any<string[]>(), Arg.Any<CancellationToken>())
            .Returns(tenant);
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var audit = Substitute.For<IAuditService>();
        var secAdmin = FakeCurrentUser
            .Authenticated()
            .WithId(Guid.NewGuid())
            .ForTenant(tenantId)
            .WithPermissions("tenant_security_policy.update");

        var currentHandler = new UpdateCurrentTenantSecurityPolicyCommandHandler(
            tenantRepo,
            secAdmin,
            uow,
            CreateLocalizer(),
            auditService: audit
        );

        var missingNullResult = await currentHandler.Handle(
            new UpdateCurrentTenantSecurityPolicyCommand(PasswordMinLength: 16, RowVersion: null),
            CancellationToken.None
        );
        missingNullResult.IsFailure.Should().BeTrue();
        missingNullResult.Error.Type.Should().Be(ErrorType.Conflict);
        missingNullResult.Error.Code.Should().Be(ErrorCodes.ConcurrencyConflict);

        var missingEmptyResult = await currentHandler.Handle(
            new UpdateCurrentTenantSecurityPolicyCommand(PasswordMinLength: 16, RowVersion: []),
            CancellationToken.None
        );
        missingEmptyResult.IsFailure.Should().BeTrue();
        missingEmptyResult.Error.Type.Should().Be(ErrorType.Conflict);
        missingEmptyResult.Error.Code.Should().Be(ErrorCodes.ConcurrencyConflict);

        var staleResult = await currentHandler.Handle(
            new UpdateCurrentTenantSecurityPolicyCommand(
                PasswordMinLength: 16,
                RowVersion: staleRowVersion
            ),
            CancellationToken.None
        );
        staleResult.IsFailure.Should().BeTrue();
        staleResult.Error.Type.Should().Be(ErrorType.Conflict);
        staleResult.Error.Code.Should().Be(ErrorCodes.ConcurrencyConflict);
        tenant.Settings.PasswordMinLength.Should().Be(10);

        var currentValidator = new UpdateCurrentTenantSecurityPolicyCommandValidator();
        var currentBehavior = new Core.Application.Behaviors.ValidationBehavior<
            UpdateCurrentTenantSecurityPolicyCommand,
            Result
        >([currentValidator]);
        foreach (var missingRv in new byte[]?[] { null, [] })
        {
            var pipelineMissing = await currentBehavior.Handle(
                new UpdateCurrentTenantSecurityPolicyCommand(
                    PasswordMinLength: 16,
                    RowVersion: missingRv
                ),
                () =>
                    currentHandler.Handle(
                        new UpdateCurrentTenantSecurityPolicyCommand(
                            PasswordMinLength: 16,
                            RowVersion: missingRv
                        ),
                        CancellationToken.None
                    ),
                CancellationToken.None
            );
            pipelineMissing.IsFailure.Should().BeTrue();
            pipelineMissing.Error.Type.Should().Be(ErrorType.Conflict);
            pipelineMissing.Error.Code.Should().Be(ErrorCodes.ConcurrencyConflict);
        }

        var pipelineStale = await currentBehavior.Handle(
            new UpdateCurrentTenantSecurityPolicyCommand(
                PasswordMinLength: 16,
                RowVersion: staleRowVersion
            ),
            () =>
                currentHandler.Handle(
                    new UpdateCurrentTenantSecurityPolicyCommand(
                        PasswordMinLength: 16,
                        RowVersion: staleRowVersion
                    ),
                    CancellationToken.None
                ),
            CancellationToken.None
        );
        pipelineStale.IsFailure.Should().BeTrue();
        pipelineStale.Error.Type.Should().Be(ErrorType.Conflict);
        pipelineStale.Error.Code.Should().Be(ErrorCodes.ConcurrencyConflict);

        var pipelineSuccess = await currentBehavior.Handle(
            new UpdateCurrentTenantSecurityPolicyCommand(
                PasswordMinLength: 16,
                RowVersion: currentRowVersion
            ),
            () =>
                currentHandler.Handle(
                    new UpdateCurrentTenantSecurityPolicyCommand(
                        PasswordMinLength: 16,
                        RowVersion: currentRowVersion
                    ),
                    CancellationToken.None
                ),
            CancellationToken.None
        );
        pipelineSuccess.IsSuccess.Should().BeTrue();
        currentRowVersion = tenant.Settings.RowVersion!;
        tenant.Settings.PasswordMinLength.Should().Be(16);

        var successResult = await currentHandler.Handle(
            new UpdateCurrentTenantSecurityPolicyCommand(
                PasswordMinLength: 16,
                PasswordExpiryDays: 90,
                RowVersion: currentRowVersion
            ),
            CancellationToken.None
        );
        successResult.IsSuccess.Should().BeTrue();
        tenant.Settings.PasswordMinLength.Should().Be(16);
        tenant.Settings.PasswordExpiryDays.Should().Be(90);
        tenant.Settings.RowVersion.Should().NotEqual(currentRowVersion);

        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync(
                "tenant_security_policy.update",
                Arg.Any<CancellationToken>()
            )
            .Returns([tenantId]);
        var drillHandler = new UpdateTenantSecurityPolicyCommandHandler(
            tenantRepo,
            dataScope,
            uow,
            secAdmin,
            CreateLocalizer()
        );
        var drillMissingRv = await drillHandler.Handle(
            new UpdateTenantSecurityPolicyCommand(
                tenantId,
                LoginLockoutThreshold: 3,
                RowVersion: null
            ),
            CancellationToken.None
        );
        drillMissingRv.IsFailure.Should().BeTrue();
        drillMissingRv.Error.Type.Should().Be(ErrorType.Conflict);
        drillMissingRv.Error.Code.Should().Be(ErrorCodes.ConcurrencyConflict);

        var drillStale = await drillHandler.Handle(
            new UpdateTenantSecurityPolicyCommand(
                tenantId,
                LoginLockoutThreshold: 3,
                RowVersion: initialVersion
            ),
            CancellationToken.None
        );
        drillStale.IsFailure.Should().BeTrue();
        drillStale.Error.Type.Should().Be(ErrorType.Conflict);

        var targetedBehavior = new Core.Application.Behaviors.ValidationBehavior<
            UpdateTenantSecurityPolicyCommand,
            Result
        >([new UpdateTenantSecurityPolicyCommandValidator()]);
        foreach (var badRv in new byte[]?[] { null, [], initialVersion })
        {
            var pipelineRefused = await targetedBehavior.Handle(
                new UpdateTenantSecurityPolicyCommand(
                    tenantId,
                    LoginLockoutThreshold: 3,
                    RowVersion: badRv
                ),
                () =>
                    drillHandler.Handle(
                        new UpdateTenantSecurityPolicyCommand(
                            tenantId,
                            LoginLockoutThreshold: 3,
                            RowVersion: badRv
                        ),
                        CancellationToken.None
                    ),
                CancellationToken.None
            );
            pipelineRefused.IsFailure.Should().BeTrue();
            pipelineRefused.Error.Type.Should().Be(ErrorType.Conflict);
            pipelineRefused.Error.Code.Should().Be(ErrorCodes.ConcurrencyConflict);
        }

        // Policy value range validation still applies cleanly when RowVersion passes/runs through pipeline
        var invalidPolicyVal = await targetedBehavior.Handle(
            new UpdateTenantSecurityPolicyCommand(
                tenantId,
                PasswordMinLength: 4,
                RowVersion: tenant.Settings.RowVersion
            ),
            () =>
                drillHandler.Handle(
                    new UpdateTenantSecurityPolicyCommand(
                        tenantId,
                        PasswordMinLength: 4,
                        RowVersion: tenant.Settings.RowVersion
                    ),
                    CancellationToken.None
                ),
            CancellationToken.None
        );
        invalidPolicyVal.IsFailure.Should().BeTrue();
        invalidPolicyVal.Error.Type.Should().Be(ErrorType.Validation);

        var targetedPipelineOk = await targetedBehavior.Handle(
            new UpdateTenantSecurityPolicyCommand(
                tenantId,
                LoginLockoutThreshold: 4,
                RowVersion: tenant.Settings.RowVersion
            ),
            () =>
                drillHandler.Handle(
                    new UpdateTenantSecurityPolicyCommand(
                        tenantId,
                        LoginLockoutThreshold: 4,
                        RowVersion: tenant.Settings.RowVersion
                    ),
                    CancellationToken.None
                ),
            CancellationToken.None
        );
        targetedPipelineOk.IsSuccess.Should().BeTrue();
        tenant.Settings.LoginLockoutThreshold.Should().Be(4);
    }

    [Fact]
    public async Task UpdateTenantSettings_ShouldBlockPasswordExpiryDays_WhileDelegatedPlatformSecAdminCanUpdatePolicy()
    {
        var tenantId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        var tenant = new Tenant
        {
            Id = tenantId,
            Code = "CLUB1",
            Name = "Club One",
            Settings = new TenantSettings { TenantId = tenantId, PasswordExpiryDays = 30 },
        };
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.GetByIdWithSettingsAsync(tenantId, Arg.Any<CancellationToken>()).Returns(tenant);
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var idEnc = CreatePassthroughEncryption();

        // 1. UpdateTenantSettingsCommand with PasswordExpiryDays must return 403 Identity.SecurityPolicyMutationForbidden
        var generalScope = Substitute.For<IDataScopeService>();
        generalScope
            .GetAccessibleTenantIdsAsync("tenants.update", Arg.Any<CancellationToken>())
            .Returns([tenantId]);
        var tenantEditor = FakeCurrentUser
            .Authenticated()
            .WithId(Guid.NewGuid())
            .ForTenant(tenantId)
            .WithPermissions("tenants.update");
        var blockedGeneral = await new UpdateTenantSettingsCommandHandler(
            tenantRepo,
            idEnc,
            generalScope,
            uow,
            Substitute.For<IPublisher>(),
            tenantEditor,
            CreateLocalizer()
        ).Handle(
            new UpdateTenantSettingsCommand(idEnc.Encrypt(tenantId), PasswordExpiryDays: 0),
            CancellationToken.None
        );
        blockedGeneral.IsFailure.Should().BeTrue();
        blockedGeneral.Error.Code.Should().Be("Identity.SecurityPolicyMutationForbidden");
        tenant.Settings.PasswordExpiryDays.Should().Be(30);

        // 2. Delegated non-protected platform security admin using REAL CurrentUserService
        // (EffectiveTenantId == null, IsSystemProtectedAdmin == false => CanAccessTenant returns false)
        var delegatedAdminId = Guid.NewGuid();
        var identity = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, delegatedAdminId.ToString("D")),
                new Claim("sub", delegatedAdminId.ToString("D")),
                new Claim("admin", "true"),
            ],
            "Bearer"
        );
        var httpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) };
        var httpAccessor = Substitute.For<IHttpContextAccessor>();
        httpAccessor.HttpContext.Returns(httpContext);

        var permCache = Substitute.For<IAdminPermissionCache>();
        var permSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "tenants.view",
            "tenant_security_policy.update",
        };
        permCache
            .GetPermissionsAsync(delegatedAdminId, Arg.Any<CancellationToken>())
            .Returns(permSet);
        permCache
            .TryGetCachedPermissions(delegatedAdminId, out Arg.Any<HashSet<string>?>())
            .Returns(call =>
            {
                call[1] = permSet;
                return true;
            });
        permCache
            .TryGetCachedIsSystemProtectedAdmin(delegatedAdminId, out Arg.Any<bool>())
            .Returns(call =>
            {
                call[1] = false;
                return true;
            });
        permCache
            .GetIsSystemProtectedAdminAsync(delegatedAdminId, Arg.Any<CancellationToken>())
            .Returns(false);

        ICurrentUser delegatedSecAdmin = new CurrentUserService(
            httpAccessor,
            Substitute.For<ILogger<CurrentUserService>>(),
            Substitute.For<IIdEncryptionService>(),
            permCache
        );
        delegatedSecAdmin.IsAuthenticated.Should().BeTrue();
        delegatedSecAdmin.IsSystemProtectedAdmin.Should().BeFalse();
        delegatedSecAdmin.EffectiveTenantId.Should().BeNull();
        delegatedSecAdmin.CanAccessTenant(tenantId).Should().BeFalse();

        tenantRepo
            .GetByIdWithSettingsAsync(otherTenantId, Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = otherTenantId,
                    Code = "CLUB2",
                    Name = "Club Two",
                    Settings = new TenantSettings
                    {
                        TenantId = otherTenantId,
                        PasswordExpiryDays = 90,
                    },
                }
            );
        var secScope = Substitute.For<IDataScopeService>();
        secScope
            .GetAccessibleTenantIdsAsync(
                "tenant_security_policy.update",
                Arg.Any<CancellationToken>()
            )
            .Returns([tenantId]);
        secScope
            .GetAccessibleTenantIdsAsync("tenants.view", Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)null);
        secScope
            .GetEffectiveScopeAsync("tenants.view", Arg.Any<CancellationToken>())
            .Returns(DataScope.AllTenants);

        // Delegated principal with all_tenants tenants.view grant obtains RowVersion via GetTenantSettingsQueryHandler
        var secPolicySvc = Substitute.For<ISecurityPolicyService>();
        secPolicySvc
            .GetEffectiveTenantSettingsAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(tenant.Settings);
        secPolicySvc
            .GetEffectivePolicyAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new EffectiveSecurityPolicyDto(
                    tenantId,
                    new PasswordPolicyDto(8, 128, true, true, true, false, 90, 3, false),
                    new LockoutPolicyDto(5, 15),
                    new MfaPolicyDto(false),
                    new SessionPolicyDto(60, 7, 30, null),
                    new VerificationPolicyDto(15, 60, 3, 1, 5, 15)
                )
            );
        var settingsQueryHandler = new GetTenantSettingsQueryHandler(
            tenantRepo,
            secPolicySvc,
            idEnc,
            secScope,
            delegatedSecAdmin,
            CreateLocalizer()
        );
        var settingsRead = await settingsQueryHandler.Handle(
            new GetTenantSettingsQuery(idEnc.Encrypt(tenantId)),
            CancellationToken.None
        );
        settingsRead.IsSuccess.Should().BeTrue();
        settingsRead.Value!.RowVersion!.Should().Equal(tenant.Settings.RowVersion);

        var secHandler = new UpdateTenantSecurityPolicyCommandHandler(
            tenantRepo,
            secScope,
            uow,
            delegatedSecAdmin,
            CreateLocalizer()
        );

        var outOfScope = await secHandler.Handle(
            new UpdateTenantSecurityPolicyCommand(
                otherTenantId,
                PasswordExpiryDays: 60,
                RowVersion: tenant.Settings.RowVersion
            ),
            CancellationToken.None
        );
        outOfScope.IsFailure.Should().BeTrue();
        outOfScope.Error.Code.Should().Be(ErrorCodes.NotFound);
        await tenantRepo
            .DidNotReceive()
            .GetByIdWithSettingsAsync(otherTenantId, Arg.Any<CancellationToken>());

        var delegatedOk = await secHandler.Handle(
            new UpdateTenantSecurityPolicyCommand(
                tenantId,
                PasswordExpiryDays: 60,
                RowVersion: settingsRead.Value.RowVersion
            ),
            CancellationToken.None
        );
        delegatedOk.IsSuccess.Should().BeTrue();
        tenant.Settings.PasswordExpiryDays.Should().Be(60);

        // 3. Unscoped non-protected platform admin (accessibleTenantIds == null, EffectiveTenantId == null) still fails closed
        secScope
            .GetAccessibleTenantIdsAsync(
                "tenant_security_policy.update",
                Arg.Any<CancellationToken>()
            )
            .Returns((IReadOnlyList<Guid>?)null);
        var unscopedFail = await secHandler.Handle(
            new UpdateTenantSecurityPolicyCommand(
                tenantId,
                PasswordExpiryDays: 45,
                RowVersion: tenant.Settings.RowVersion
            ),
            CancellationToken.None
        );
        unscopedFail.IsFailure.Should().BeTrue();
        unscopedFail.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    // ── F-SEC-002 & F-SEC-012: Branding & Theme JSON Sanitization ────────────────

    [Theory]
    [InlineData("""{"customCss":"body{display:none}"}""")]
    [InlineData("""{"cardBg":"@import url(https://evil.test/x.css);"}""")]
    [InlineData("""{"cardBg":"\\69mport 'https://evil.test/x.css'"}""")]
    [InlineData("""{"cardBg":"@/*bypass*/import 'https://evil.test/x.css'"}""")]
    [InlineData("""{"accent":"expression(alert(1))"}""")]
    [InlineData("""{"bg":"image-set(url(https://evil.test/ping.png) 1x)"}""")]
    [InlineData(
        """{"bg":"cross-fade(url(https://evil.test/a.png), url(https://evil.test/b.png))"}"""
    )]
    [InlineData("""{"headline":"<script>alert(1)</script>"}""")]
    [InlineData("""{"subtitle":"</style><script>alert(1)</script>"}""")]
    [InlineData("""{"logoUrl":"javascript:alert(1)"}""")]
    [InlineData("""{"logoUrl":"http://insecure.example.com/logo.png"}""")]
    [InlineData("""{"btn":"<img src=x onerror=alert(1)>"}""")]
    [InlineData("""{"__proto__":{"isAdmin":true}}""")]
    [InlineData("""{"a":{"b":{"c":{"d":{"e":{"f":{"g":"too-deep"}}}}}}}""")]
    [InlineData("""{"primaryColor":"#fff; } body { color: red"}""")]
    [InlineData("""{"tokens":{"color.surface":"#fff; } body { color: red"}}""")]
    [InlineData("""{"tokens":{"radius.card":"12px; background:red"}}""")]
    [InlineData("""{"logoUrl":"data:text/html;base64,SGVsbG8="}""")]
    [InlineData("""{"iconUrl":"data:image/svg+xml;charset=utf-8,hello"}""")]
    [InlineData("""{"logoUrl":"data:text\\/html,<script>alert(1)</script>"}""")]
    [InlineData("""{"iconUrl":"data:image\\/svg\\+xml,<svg/>"}""")]
    [InlineData("""{"tokens":{"font.heading":"Evil External Font"}}""")]
    [InlineData("""{"tokens":{"font.body":"Inter:wght@400"}}""")]
    [InlineData(
        """{"blocks":[{"type":"avatarStack","props":{"avatarUrls":["https://cdn.scripe.org/a.png","javascript:alert(1)"]}}]}"""
    )]
    [InlineData(
        """{"blocks":[{"type":"avatarStack","props":{"avatarUrls":["https://169.254.169.254/latest/meta-data"]}}]}"""
    )]
    [InlineData("""{"blocks":[{"type":"testimonial","props":{"avatar":"javascript:alert(1)"}}]}""")]
    public void BrandingJsonSanitizer_ShouldRejectDangerousPayloads(string maliciousJson)
    {
        var result = BrandingJsonSanitizer.ValidateAndSanitizeObjectJson(
            maliciousJson,
            "LoginBrandingJson",
            20000
        );

        result.IsValid.Should().BeFalse($"payload '{maliciousJson}' must be rejected.");
        result.SanitizedJson.Should().BeNull();
    }

    [Fact]
    public void BrandingJsonSanitizer_ShouldAcceptValidBrandingAndAllowlistPayloads()
    {
        var validBranding =
            """{"primaryColor":"#7c3aed","logoUrl":"https://cdn.scripe.org/logo.png","headline":"Welcome Club","tokens":{"color.primary":"#7c3aed","font.heading":"Plus Jakarta Sans","font.body":"Cairo","radius.card":"16px"}}""";
        var brandingRes = BrandingJsonSanitizer.ValidateAndSanitizeObjectJson(
            validBranding,
            "LoginBrandingJson",
            20000
        );
        brandingRes.IsValid.Should().BeTrue();
        brandingRes.SanitizedJson.Should().NotBeNullOrWhiteSpace();

        var validLayouts = """["nexus","compact"]""";
        var layoutRes = BrandingJsonSanitizer.ValidateAndSanitizeStringArrayJson(
            validLayouts,
            "AllowedLayoutsJson",
            5000
        );
        layoutRes.IsValid.Should().BeTrue();

        var badLayouts = """["<script>alert(1)</script>"]""";
        BrandingJsonSanitizer
            .ValidateAndSanitizeStringArrayJson(badLayouts, "AllowedLayoutsJson", 5000)
            .IsValid.Should()
            .BeFalse();
    }

    [Fact]
    public void DashboardThemeJsonValidator_ShouldPreserveCustomizedFlagAndRejectScalarTypeBugs()
    {
        // 1. colorThemeCustomized preserved
        var withCustomized =
            """{"colorTheme":"blue","colorThemeCustomized":true,"toastDuration":1500}""";
        var validRes = DashboardThemeJsonValidator.TryValidateStrict(withCustomized);
        validRes.IsValid.Should().BeTrue();
        using (var doc = JsonDocument.Parse(validRes.SanitizedJson!))
        {
            doc.RootElement.TryGetProperty("colorThemeCustomized", out var prop).Should().BeTrue();
            prop.GetBoolean().Should().BeTrue();
        }

        // 2. Non-string HexColorKeys rejected cleanly
        var nonStringHex = """{"customPrimaryColor":{"evil":1}}""";
        DashboardThemeJsonValidator.TryValidateStrict(nonStringHex).IsValid.Should().BeFalse();

        // 3. Float/overflow toastDuration handled via TryGetInt32 without throwing
        var floatDuration = """{"toastDuration":12.5}""";
        DashboardThemeJsonValidator.TryValidateStrict(floatDuration).IsValid.Should().BeFalse();
        var overflowDuration = """{"toastDuration":9999999999999}""";
        DashboardThemeJsonValidator.TryValidateStrict(overflowDuration).IsValid.Should().BeFalse();
    }

    [Theory]
    [InlineData("""{"greeting":{"title":"<script>alert(1)</script>"}}""")]
    [InlineData("""{"kpiCards":[{"label":"\\69mport 'evil'"}]}""")]
    public void DashboardThemeJsonValidator_ShouldRejectNestedObjectAndArrayInjection(
        string payload
    )
    {
        DashboardThemeJsonValidator.TryValidateStrict(payload).IsValid.Should().BeFalse();
    }

    [Fact]
    public async Task UpdateSystemSettings_AndPublishBranding_ShouldRejectPoisonedPayloads()
    {
        var tenantId = Guid.NewGuid();
        var tenantRepo = Substitute.For<ITenantRepository>();
        var customRepo = Substitute.For<ICustomizationRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();

        var protectedSys = FakeCurrentUser
            .SystemProtectedAdmin()
            .WithId(Guid.NewGuid())
            .WithPermissions("system_settings.update");
        var sysHandler = new UpdateSystemSettingsCommandHandler(customRepo, uow, protectedSys);
        var poisonedSysRes = await sysHandler.Handle(
            new UpdateSystemSettingsCommand(
                DashboardThemeJson: """{"customPrimaryColor":{"not":"a-string"}}"""
            ),
            CancellationToken.None
        );
        poisonedSysRes.IsFailure.Should().BeTrue();
        poisonedSysRes.Error.Type.Should().Be(ErrorType.Validation);

        // Stored legacy draft with CSS injection cannot be promoted live during publish
        var tenant = new Tenant
        {
            Id = tenantId,
            Code = "C1",
            Name = "Club 1",
            Settings = new TenantSettings
            {
                TenantId = tenantId,
                SettingsVersion = 1,
                DraftBrandingJson = """{"customCss":"@import 'https://evil.test/x.css';"}""",
            },
        };
        tenantRepo.GetByIdWithSettingsAsync(tenantId, Arg.Any<CancellationToken>()).Returns(tenant);
        tenantRepo
            .GetByIdAsync(tenantId, Arg.Any<string[]>(), Arg.Any<CancellationToken>())
            .Returns(tenant);
        var tenantAdmin = FakeCurrentUser
            .Authenticated()
            .WithId(Guid.NewGuid())
            .ForTenant(tenantId)
            .WithPermissions("tenant_settings.update");
        var pubHandler = new PublishTenantBrandingCommandHandler(
            tenantRepo,
            customRepo,
            uow,
            tenantAdmin,
            CreateLocalizer()
        );
        var pubRes = await pubHandler.Handle(
            new PublishTenantBrandingCommand(ExpectedVersion: 1),
            CancellationToken.None
        );
        pubRes.IsFailure.Should().BeTrue();
        pubRes.Error.Type.Should().Be(ErrorType.Validation);
        tenant.Settings.LoginBrandingJson.Should().BeNull();
    }

    // ── F-SEC-011: DB-Aligned Validator Bounds ──────────────────────────────────

    [Fact]
    public void SettingsValidators_ShouldEnforceDatabaseAlignedLengthsAndFormats()
    {
        var adminValidator = new UpdateCurrentAdminSettingsCommandValidator();
        adminValidator
            .Validate(new UpdateCurrentAdminSettingsCommand(new string('a', 10001)))
            .IsValid.Should()
            .BeFalse();

        var currentValidator = new UpdateCurrentTenantSettingsCommandValidator();
        currentValidator
            .Validate(new UpdateCurrentTenantSettingsCommand(PrimaryColor: "not-a-hex-color-token"))
            .IsValid.Should()
            .BeFalse();
        currentValidator
            .Validate(
                new UpdateCurrentTenantSettingsCommand(
                    AuthPagesBrandingJson: new string('a', 15001)
                )
            )
            .IsValid.Should()
            .BeFalse();
        currentValidator
            .Validate(
                new UpdateCurrentTenantSettingsCommand(
                    LogoUrl: $"https://cdn.scripe.org/{new string('a', 450)}.png"
                )
            )
            .IsValid.Should()
            .BeTrue();
        currentValidator
            .Validate(
                new UpdateCurrentTenantSettingsCommand(SlotConfigJson: new string('a', 10000))
            )
            .IsValid.Should()
            .BeTrue();
    }

    // ── F-SEC-010 & F-SEC-014: Draft Strip + Complete IsSafeMode Bypass ─────────

    [Fact]
    public async Task PublicAndCurrentBrandingQueries_ShouldStripDrafts_AndBypassAllVisualsInSafeMode()
    {
        var tenantId = Guid.NewGuid();
        var enc = CreatePassthroughEncryption();
        var sysDefaults = new SystemSettings
        {
            DefaultCompanyName = "Platform Co",
            DefaultLogoUrl = "https://cdn.scripe.org/default-logo.png",
            DefaultFaviconUrl = "https://cdn.scripe.org/default-fav.ico",
            DefaultPrimaryColor = "#111111",
            DefaultSecondaryColor = "#222222",
            DefaultTermsOfServiceUrl = "https://scripe.org/tos",
            DefaultPrivacyPolicyUrl = "https://scripe.org/privacy",
            DraftBrandingJson = """{"secret":"draft"}""",
        };
        var tenant = new Tenant
        {
            Id = tenantId,
            Code = "C1",
            Name = "Club One",
            IsActive = true,
            Settings = new TenantSettings
            {
                TenantId = tenantId,
                CompanyName = "Club One Co",
                LogoUrl = "https://club.example/evil-logo.png",
                FaviconUrl = "https://club.example/evil-fav.ico",
                PrimaryColor = "#FF0000",
                SecondaryColor = "#00FF00",
                DashboardThemeJson = """{"colorTheme":"crimson"}""",
                LoginBrandingJson = """{"bg":"custom"}""",
                DraftBrandingJson = """{"unpublished":"secret-draft"}""",
                TermsOfServiceUrl = "https://club.example/tos",
                PrivacyPolicyUrl = "https://club.example/privacy",
                IsSafeMode = true,
            },
        };

        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.GetByIdWithSettingsAsync(tenantId, Arg.Any<CancellationToken>()).Returns(tenant);
        tenantRepo
            .GetByIdAsync(tenantId, Arg.Any<string[]>(), Arg.Any<CancellationToken>())
            .Returns(tenant);
        tenantRepo.GetByCodeAsync("c1", Arg.Any<CancellationToken>()).Returns(tenant);
        var customRepo = Substitute.For<ICustomizationRepository>();
        customRepo.GetSystemSettingsAsync(Arg.Any<CancellationToken>()).Returns(sysDefaults);
        var secPolicy = Substitute.For<ISecurityPolicyService>();
        var config = new ConfigurationBuilder().Build();

        // System-level GetCurrentTenantBranding must strip DraftBrandingJson
        var sysUser = FakeCurrentUser.SystemProtectedAdmin().WithId(Guid.NewGuid());
        var brandingHandler = new GetCurrentTenantBrandingQueryHandler(
            tenantRepo,
            customRepo,
            secPolicy,
            enc,
            config,
            sysUser
        );
        var sysBranding = await brandingHandler.Handle(
            new GetCurrentTenantBrandingQuery(),
            CancellationToken.None
        );
        sysBranding.IsSuccess.Should().BeTrue();
        sysBranding.Value!.DraftBrandingJson.Should().BeNull();

        // Tenant GetCurrentTenantBranding under IsSafeMode=true must strip drafts AND bypass custom theme/logo/colors
        var tenantUser = FakeCurrentUser.Authenticated().WithId(Guid.NewGuid()).ForTenant(tenantId);
        var tenantBrandingHandler = new GetCurrentTenantBrandingQueryHandler(
            tenantRepo,
            customRepo,
            secPolicy,
            enc,
            config,
            tenantUser
        );
        var tenantBranding = await tenantBrandingHandler.Handle(
            new GetCurrentTenantBrandingQuery(),
            CancellationToken.None
        );
        tenantBranding.IsSuccess.Should().BeTrue();
        tenantBranding.Value!.DraftBrandingJson.Should().BeNull();
        tenantBranding.Value.IsSafeMode.Should().BeTrue();
        tenantBranding.Value.DashboardThemeJson.Should().BeNull();
        tenantBranding.Value.LogoUrl.Should().Be("https://cdn.scripe.org/default-logo.png");
        tenantBranding.Value.PrimaryColor.Should().Be("#111111");
        tenantBranding.Value.TermsOfServiceUrl.Should().Be("https://scripe.org/tos");

        // ResolveTenantByDomainQueryHandler under IsSafeMode=true must match identically
        var resolveHandler = new ResolveTenantByDomainQueryHandler(
            tenantRepo,
            Substitute.For<ITenantDomainRepository>(),
            customRepo,
            secPolicy,
            enc,
            CreateLocalizer(),
            Substitute.For<IHostEnvironment>()
        );
        var resolved = await resolveHandler.Handle(
            new ResolveTenantByDomainQuery(null, "c1"),
            CancellationToken.None
        );
        resolved.IsSuccess.Should().BeTrue();
        resolved.Value!.DraftBrandingJson.Should().BeNull();
        resolved.Value.IsSafeMode.Should().BeTrue();
        resolved.Value.DashboardThemeJson.Should().BeNull();
        resolved.Value.LogoUrl.Should().Be("https://cdn.scripe.org/default-logo.png");
        resolved.Value.PrimaryColor.Should().Be("#111111");
        resolved.Value.PrivacyPolicyUrl.Should().Be("https://scripe.org/privacy");

        // R6-16: With IsSafeMode disabled, both queries still strip DraftBrandingJson while serving published branding.
        tenant.Settings.IsSafeMode = false;
        var normalBranding = await tenantBrandingHandler.Handle(
            new GetCurrentTenantBrandingQuery(),
            CancellationToken.None
        );
        normalBranding.IsSuccess.Should().BeTrue();
        normalBranding.Value!.IsSafeMode.Should().BeFalse();
        normalBranding.Value.DraftBrandingJson.Should().BeNull();
        normalBranding.Value.LogoUrl.Should().Be("https://club.example/evil-logo.png");
        normalBranding.Value.PrimaryColor.Should().Be("#FF0000");

        var normalResolved = await resolveHandler.Handle(
            new ResolveTenantByDomainQuery(null, "c1"),
            CancellationToken.None
        );
        normalResolved.IsSuccess.Should().BeTrue();
        normalResolved.Value!.IsSafeMode.Should().BeFalse();
        normalResolved.Value.DraftBrandingJson.Should().BeNull();
        normalResolved.Value.LogoUrl.Should().Be("https://club.example/evil-logo.png");
        normalResolved.Value.PrimaryColor.Should().Be("#FF0000");
    }

    // ── F-SEC-003 & F-SEC-016: Menu Override Isolation + Cycle Detection & Preset Slugs ──

    [Fact]
    public async Task SaveMenuOverride_ShouldStampTenantOnUserScope_BlockImpersonation_AndRejectCycles()
    {
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var menuA = Guid.NewGuid();
        var menuB = Guid.NewGuid();
        var menuC = Guid.NewGuid();

        var menuRepo = Substitute.For<IMenuItemRepository>();
        menuRepo
            .GetByIdAsync(menuA, Arg.Any<CancellationToken>())
            .Returns(
                new MenuItem
                {
                    Id = menuA,
                    Slug = "a",
                    NameEn = "A",
                    NameAr = "أ",
                }
            );
        menuRepo
            .GetByIdAsync(menuB, Arg.Any<CancellationToken>())
            .Returns(
                new MenuItem
                {
                    Id = menuB,
                    Slug = "b",
                    NameEn = "B",
                    NameAr = "ب",
                }
            );
        menuRepo
            .GetByIdAsync(menuC, Arg.Any<CancellationToken>())
            .Returns(
                new MenuItem
                {
                    Id = menuC,
                    Slug = "c",
                    NameEn = "C",
                    NameAr = "ج",
                }
            );
        menuRepo
            .GetAllActiveAsync(Arg.Any<CancellationToken>())
            .Returns([
                new MenuItem
                {
                    Id = menuA,
                    Slug = "a",
                    NameEn = "A",
                    NameAr = "أ",
                    ParentMenuItemId = null,
                },
                new MenuItem
                {
                    Id = menuB,
                    Slug = "b",
                    NameEn = "B",
                    NameAr = "ب",
                    ParentMenuItemId = menuA,
                },
                new MenuItem
                {
                    Id = menuC,
                    Slug = "c",
                    NameEn = "C",
                    NameAr = "ج",
                    ParentMenuItemId = menuB,
                },
            ]);

        var overrideRepo = Substitute.For<ITenantMenuOverrideRepository>();
        TenantMenuOverride? capturedCreate = null;
        overrideRepo
            .AddAsync(
                Arg.Do<TenantMenuOverride>(o => capturedCreate = o),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci => Task.FromResult(ci.Arg<TenantMenuOverride>()));

        var uow = Substitute.For<IIdentityUnitOfWork>();
        uow.ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result<Guid>>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.Arg<Func<CancellationToken, Task<Result<Guid>>>>()(ci.Arg<CancellationToken>())
            );
        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(adminId)
            .ForTenant(tenantId)
            .WithPermissions("menus.customize", "menus.customize_tenant");

        var handler = new SaveMenuOverrideCommandHandler(
            overrideRepo,
            menuRepo,
            caller,
            uow,
            CreateLocalizer()
        );

        // 1. User-scoped override stamps TenantId = EffectiveTenantId
        var saveRes = await handler.Handle(
            new SaveMenuOverrideCommand(
                menuB,
                MenuOverrideScope.User,
                null,
                null,
                null,
                null,
                false
            ),
            CancellationToken.None
        );
        saveRes.IsSuccess.Should().BeTrue();
        capturedCreate.Should().NotBeNull();
        capturedCreate!.Scope.Should().Be(MenuOverrideScope.User);
        capturedCreate.TenantId.Should().Be(tenantId);

        // 2. Self-parent cycle rejected
        var selfCycle = await handler.Handle(
            new SaveMenuOverrideCommand(
                menuA,
                MenuOverrideScope.Tenant,
                null,
                null,
                null,
                menuA,
                false
            ),
            CancellationToken.None
        );
        selfCycle.IsFailure.Should().BeTrue();
        selfCycle.Error.Type.Should().Be(ErrorType.Validation);

        // 3. Multi-hop ancestor cycle (A -> C where C -> B -> A) rejected
        var multiHopCycle = await handler.Handle(
            new SaveMenuOverrideCommand(
                menuA,
                MenuOverrideScope.Tenant,
                null,
                null,
                null,
                menuC,
                false
            ),
            CancellationToken.None
        );
        multiHopCycle.IsFailure.Should().BeTrue();
        multiHopCycle.Error.Type.Should().Be(ErrorType.Validation);

        // 4. Impersonating admin cannot alter personal User-scope menu override
        var impersonator = Substitute.For<ICurrentUser>();
        impersonator.IsImpersonating.Returns(true);
        impersonator.Id.Returns(adminId);
        impersonator.EffectiveTenantId.Returns(tenantId);
        impersonator.HasPermission("menus.customize").Returns(true);
        var impRes = await new SaveMenuOverrideCommandHandler(
            overrideRepo,
            menuRepo,
            impersonator,
            uow,
            CreateLocalizer()
        ).Handle(
            new SaveMenuOverrideCommand(
                menuA,
                MenuOverrideScope.User,
                null,
                null,
                null,
                null,
                true
            ),
            CancellationToken.None
        );
        impRes.IsFailure.Should().BeTrue();
        impRes.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task DeleteMenuOverride_ShouldRefuseCrossTenantUserOverride_EvenWhenAdminIdMatches()
    {
        var adminId = Guid.NewGuid();
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var overrideId = Guid.NewGuid();

        var overrideRepo = Substitute.For<ITenantMenuOverrideRepository>();
        overrideRepo
            .GetByIdAsync(overrideId, Arg.Any<CancellationToken>())
            .Returns(
                new TenantMenuOverride
                {
                    Id = overrideId,
                    Scope = MenuOverrideScope.User,
                    AdminId = adminId,
                    TenantId = tenantB,
                }
            );
        var callerInTenantA = FakeCurrentUser
            .Authenticated()
            .WithId(adminId)
            .ForTenant(tenantA)
            .WithPermissions("menus.customize");

        var handler = new DeleteMenuOverrideCommandHandler(
            overrideRepo,
            callerInTenantA,
            Substitute.For<IIdentityUnitOfWork>(),
            CreateLocalizer()
        );

        var res = await handler.Handle(
            new DeleteMenuOverrideCommand(overrideId),
            CancellationToken.None
        );
        res.IsFailure.Should().BeTrue();
        res.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task SaveDashboardPreset_ShouldScopeSlugPerTenant_AndEnforceQuota()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var customRepo = Substitute.For<ICustomizationRepository>();
        var savedSlugs = new List<string>();
        customRepo
            .AddDashboardPresetAsync(
                Arg.Do<DashboardPreset>(p => savedSlugs.Add(p.Slug)),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.CompletedTask);
        customRepo.CountTenantPresetsAsync(tenantA, Arg.Any<CancellationToken>()).Returns(0);
        customRepo.CountTenantPresetsAsync(tenantB, Arg.Any<CancellationToken>()).Returns(3);

        var tenantRepo = Substitute.For<ITenantRepository>();
        foreach (var tid in new[] { tenantA, tenantB })
        {
            tenantRepo
                .GetByIdAsync(tid, Arg.Any<string[]>(), Arg.Any<CancellationToken>())
                .Returns(
                    new Tenant
                    {
                        Id = tid,
                        Code = tid.ToString("N")[..4],
                        Name = "Tenant",
                        Settings = new TenantSettings
                        {
                            TenantId = tid,
                            DashboardThemeJson = """{"colorTheme":"blue"}""",
                        },
                    }
                );
        }

        var features = Substitute.For<IFeatureChecker>();
        features
            .IsEnabledAsync(
                Arg.Any<Guid>(),
                "Identity.DashboardBuilder.Presets.Enabled",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        features
            .GetLimitAsync(
                Arg.Any<Guid>(),
                "Identity.DashboardBuilder.Presets.MaxSaved",
                Arg.Any<CancellationToken>()
            )
            .Returns(3);

        var callerA = FakeCurrentUser
            .Authenticated()
            .WithId(Guid.NewGuid())
            .ForTenant(tenantA)
            .WithPermissions("tenant_settings.update");
        var uowA = Substitute.For<IIdentityUnitOfWork>();
        uowA.ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.Arg<Func<CancellationToken, Task<Result>>>()(ci.Arg<CancellationToken>())
            );
        var handlerA = new SaveDashboardPresetCommandHandler(
            customRepo,
            tenantRepo,
            CreatePassthroughEncryption(),
            uowA,
            callerA,
            CreateLocalizer(),
            features
        );
        var saveA = await handlerA.Handle(
            new SaveDashboardPresetCommand("Executive"),
            CancellationToken.None
        );
        saveA.IsSuccess.Should().BeTrue();
        savedSlugs.Should().ContainSingle(s => s.EndsWith(tenantA.ToString("N")[..8]));

        var callerB = FakeCurrentUser
            .Authenticated()
            .WithId(Guid.NewGuid())
            .ForTenant(tenantB)
            .WithPermissions("tenant_settings.update");
        var uowB = Substitute.For<IIdentityUnitOfWork>();
        uowB.ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.Arg<Func<CancellationToken, Task<Result>>>()(ci.Arg<CancellationToken>())
            );
        var handlerB = new SaveDashboardPresetCommandHandler(
            customRepo,
            tenantRepo,
            CreatePassthroughEncryption(),
            uowB,
            callerB,
            CreateLocalizer(),
            features
        );
        var quotaB = await handlerB.Handle(
            new SaveDashboardPresetCommand("Executive"),
            CancellationToken.None
        );
        quotaB.IsFailure.Should().BeTrue();
        quotaB.Error.Code.Should().Be(ErrorCodes.QuotaExceeded);
    }

    [Fact]
    public async Task DashboardPresets_ShouldRequireFeatureFlag_AndIncrementVersionAndAuditLogOnApply()
    {
        typeof(IRequireFeature)
            .IsAssignableFrom(typeof(ApplyDashboardPresetCommand))
            .Should()
            .BeTrue();
        typeof(IRequireFeature)
            .IsAssignableFrom(typeof(SaveDashboardPresetCommand))
            .Should()
            .BeTrue();
        typeof(IRequireFeature)
            .IsAssignableFrom(typeof(DeleteDashboardPresetCommand))
            .Should()
            .BeTrue();

        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var presetId = Guid.NewGuid();
        var enc = CreatePassthroughEncryption();
        var customRepo = Substitute.For<ICustomizationRepository>();
        customRepo
            .GetDashboardPresetByIdAsync(presetId, Arg.Any<CancellationToken>())
            .Returns(
                new DashboardPreset
                {
                    Id = presetId,
                    Name = "Corporate Blue",
                    Slug = "corporate-blue",
                    IsSystem = true,
                    ThemeDataJson = """{"colorTheme":"blue","compactMode":true}""",
                }
            );
        SettingsAuditLog? auditEntry = null;
        customRepo
            .AddAuditLogAsync(
                Arg.Do<SettingsAuditLog>(a => auditEntry = a),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.CompletedTask);

        var tenant = new Tenant
        {
            Id = tenantId,
            Code = "C1",
            Name = "Club 1",
            Settings = new TenantSettings
            {
                TenantId = tenantId,
                SettingsVersion = 4,
                DashboardThemeJson = """{"colorTheme":"default"}""",
            },
        };
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .GetByIdAsync(tenantId, Arg.Any<string[]>(), Arg.Any<CancellationToken>())
            .Returns(tenant);
        var uow = Substitute.For<IIdentityUnitOfWork>();

        var disabledFeatures = Substitute.For<IFeatureChecker>();
        disabledFeatures
            .IsEnabledAsync(
                tenantId,
                "Identity.DashboardBuilder.Presets.Enabled",
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(adminId)
            .ForTenant(tenantId)
            .WithPermissions("tenant_settings.update");

        var disabledApply = await new ApplyDashboardPresetCommandHandler(
            customRepo,
            tenantRepo,
            enc,
            uow,
            caller,
            CreateLocalizer(),
            disabledFeatures
        ).Handle(new ApplyDashboardPresetCommand(enc.Encrypt(presetId)), CancellationToken.None);
        disabledApply.IsFailure.Should().BeTrue();
        disabledApply.Error.Code.Should().Be(ErrorCodes.FeatureDisabled);
        tenant.Settings.SettingsVersion.Should().Be(4);
        auditEntry.Should().BeNull();

        customRepo
            .GetDashboardPresetByIdAsync(presetId, Arg.Any<CancellationToken>())
            .Returns(
                new DashboardPreset
                {
                    Id = presetId,
                    Name = "Corporate Blue",
                    Slug = "corporate-blue",
                    IsSystem = false,
                    TenantId = tenantId,
                    ThemeDataJson = """{"colorTheme":"blue","compactMode":true}""",
                }
            );
        var disabledDelete = await new DeleteDashboardPresetCommandHandler(
            customRepo,
            enc,
            uow,
            caller,
            CreateLocalizer(),
            disabledFeatures
        ).Handle(new DeleteDashboardPresetCommand(enc.Encrypt(presetId)), CancellationToken.None);
        disabledDelete.IsFailure.Should().BeTrue();
        disabledDelete.Error.Code.Should().Be(ErrorCodes.FeatureDisabled);
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());

        customRepo
            .GetDashboardPresetByIdAsync(presetId, Arg.Any<CancellationToken>())
            .Returns(
                new DashboardPreset
                {
                    Id = presetId,
                    Name = "Corporate Blue",
                    Slug = "corporate-blue",
                    IsSystem = true,
                    ThemeDataJson = """{"colorTheme":"blue","compactMode":true}""",
                }
            );

        var enabledFeatures = Substitute.For<IFeatureChecker>();
        enabledFeatures
            .IsEnabledAsync(
                tenantId,
                "Identity.DashboardBuilder.Presets.Enabled",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var okApply = await new ApplyDashboardPresetCommandHandler(
            customRepo,
            tenantRepo,
            enc,
            uow,
            caller,
            CreateLocalizer(),
            enabledFeatures
        ).Handle(new ApplyDashboardPresetCommand(enc.Encrypt(presetId)), CancellationToken.None);
        okApply.IsSuccess.Should().BeTrue();
        await uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        tenant.Settings.SettingsVersion.Should().Be(5);
        auditEntry.Should().NotBeNull();
        auditEntry!.ChangeType.Should().Be("preset-apply");
        auditEntry.VersionNumber.Should().Be(5);
        auditEntry.PreviousValueJson.Should().Be("""{"colorTheme":"default"}""");
        auditEntry.NewValueJson.Should().Contain("blue");
    }

    // ── F-SEC-004: Admin Settings Key Whitelist Enforcement ────────────────────

    [Fact]
    public async Task UpdateCurrentAdminSettings_ShouldEnforceKeyWhitelist_AndSanitizeThemeJson()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var adminRepo = Substitute.For<IAdminRepository>();
        adminRepo
            .GetByIdTrackedIgnoreFiltersAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(
                new Admin
                {
                    Id = adminId,
                    TenantId = tenantId,
                    Email = "admin@club.org",
                    Username = "admin",
                    PasswordHash = "h",
                }
            );
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .GetByIdWithSettingsReadOnlyAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = tenantId,
                    Code = "C1",
                    Name = "Club 1",
                    Settings = new TenantSettings
                    {
                        TenantId = tenantId,
                        AllowAdminThemeOverride = true,
                        AllowedAdminSettingsJson = """["colorTheme"]""",
                    },
                }
            );
        var uow = Substitute.For<IIdentityUnitOfWork>();
        uow.ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result<Guid>>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.Arg<Func<CancellationToken, Task<Result<Guid>>>>()(ci.Arg<CancellationToken>())
            );
        var caller = FakeCurrentUser.Authenticated().WithId(adminId).ForTenant(tenantId);
        var handler = new UpdateCurrentAdminSettingsCommandHandler(
            adminRepo,
            uow,
            caller,
            CreateLocalizer(),
            tenantRepo
        );

        var disallowed = await handler.Handle(
            new UpdateCurrentAdminSettingsCommand("""{"compactMode":true}"""),
            CancellationToken.None
        );
        disallowed.IsFailure.Should().BeTrue();
        disallowed.Error.Code.Should().Be(ErrorCodes.Forbidden);

        var allowed = await handler.Handle(
            new UpdateCurrentAdminSettingsCommand("""{"colorTheme":"emerald"}"""),
            CancellationToken.None
        );
        allowed.IsSuccess.Should().BeTrue();
    }

    // ── F-BE-ARCH-05: FeatureGate Placement Invariant ──────────────────────────

    [Fact]
    public void PublicAndPlatformBrandingQueries_MustNotImplementIRequireFeature()
    {
        typeof(IRequireFeature)
            .IsAssignableFrom(typeof(ResolveTenantByDomainQuery))
            .Should()
            .BeFalse();
        typeof(IRequireFeature)
            .IsAssignableFrom(typeof(GetCurrentTenantBrandingQuery))
            .Should()
            .BeFalse();
        typeof(IRequireFeature).IsAssignableFrom(typeof(GetSystemSettingsQuery)).Should().BeFalse();
        typeof(IRequireFeature)
            .IsAssignableFrom(typeof(GetCurrentTenantSettingsQuery))
            .Should()
            .BeFalse();
        typeof(IRequireFeature)
            .IsAssignableFrom(typeof(GetCurrentAdminSettingsQuery))
            .Should()
            .BeFalse();
        typeof(IRequireFeature)
            .IsAssignableFrom(typeof(GetDashboardPresetsQuery))
            .Should()
            .BeTrue();
        ((IRequireFeature)new GetDashboardPresetsQuery())
            .RequiredFeatureName.Should()
            .Be("Identity.DashboardBuilder.Presets.Enabled");
        typeof(IRequireFeature)
            .IsAssignableFrom(typeof(UpdateCurrentTenantSecurityPolicyCommand))
            .Should()
            .BeTrue();
    }

    [Fact]
    public async Task GetDashboardPresets_ShouldRequirePresetsFeatureGate_WithPlatformAdminBypass()
    {
        var tenantId = Guid.NewGuid();
        var customRepo = Substitute.For<ICustomizationRepository>();
        customRepo
            .GetDashboardPresetsAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns([
                new DashboardPreset
                {
                    Id = Guid.NewGuid(),
                    Name = "Sys",
                    Slug = "sys",
                    ThemeDataJson = """{"colorTheme":"blue"}""",
                    IsSystem = true,
                    IsActive = true,
                },
            ]);
        var idEnc = CreatePassthroughEncryption();
        var features = Substitute.For<IFeatureChecker>();
        features
            .IsEnabledAsync(
                tenantId,
                "Identity.DashboardBuilder.Presets.Enabled",
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        var tenantCaller = FakeCurrentUser
            .Authenticated()
            .WithId(Guid.NewGuid())
            .ForTenant(tenantId)
            .WithPermissions("tenant_settings.view");
        var handler = new GetDashboardPresetsQueryHandler(
            customRepo,
            idEnc,
            tenantCaller,
            CreateLocalizer()
        );
        var blockedBehavior = new Core.Application.Behaviors.FeatureCheckBehavior<
            GetDashboardPresetsQuery,
            Result<List<DashboardPresetListResponse>>
        >(features, tenantCaller, CreateLocalizer());

        var disabledRes = await blockedBehavior.Handle(
            new GetDashboardPresetsQuery(),
            () => handler.Handle(new GetDashboardPresetsQuery(), CancellationToken.None),
            CancellationToken.None
        );
        disabledRes.IsFailure.Should().BeTrue();
        disabledRes.Error.Type.Should().Be(ErrorType.Forbidden);

        features
            .IsEnabledAsync(
                tenantId,
                "Identity.DashboardBuilder.Presets.Enabled",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        var enabledRes = await blockedBehavior.Handle(
            new GetDashboardPresetsQuery(),
            () => handler.Handle(new GetDashboardPresetsQuery(), CancellationToken.None),
            CancellationToken.None
        );
        enabledRes.IsSuccess.Should().BeTrue();
        enabledRes.Value.Should().HaveCount(1);

        var platformAdmin = FakeCurrentUser
            .SystemProtectedAdmin()
            .WithId(Guid.NewGuid())
            .WithPermissions("system_settings.view");
        var platformHandler = new GetDashboardPresetsQueryHandler(
            customRepo,
            idEnc,
            platformAdmin,
            CreateLocalizer()
        );
        var platformBehavior = new Core.Application.Behaviors.FeatureCheckBehavior<
            GetDashboardPresetsQuery,
            Result<List<DashboardPresetListResponse>>
        >(features, platformAdmin, CreateLocalizer());
        var platformRes = await platformBehavior.Handle(
            new GetDashboardPresetsQuery(),
            () => platformHandler.Handle(new GetDashboardPresetsQuery(), CancellationToken.None),
            CancellationToken.None
        );
        platformRes.IsSuccess.Should().BeTrue();
    }

    // ── Real ValidationBehavior Pipeline Precedence (#4921703521) ───────────────

    [Fact]
    public async Task ValidationBehaviorPipeline_Returns403ForSecurityPolicyMutations_EvenWithOutOfRangePolicyValues_WhileRejectingInvalidNonPolicySettingsWith422()
    {
        var tenantId = Guid.NewGuid();
        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(Guid.NewGuid())
            .ForTenant(tenantId)
            .WithPermissions("tenant_settings.update", "tenants.update");
        var tenantRepo = Substitute.For<ITenantRepository>();
        var customRepo = Substitute.For<ICustomizationRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var idEnc = CreatePassthroughEncryption();
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("tenants.update", Arg.Any<CancellationToken>())
            .Returns([tenantId]);

        var currentHandler = new UpdateCurrentTenantSettingsCommandHandler(
            tenantRepo,
            customRepo,
            caller,
            uow,
            CreateLocalizer()
        );
        var currentBehavior = new Core.Application.Behaviors.ValidationBehavior<
            UpdateCurrentTenantSettingsCommand,
            Result
        >([new UpdateCurrentTenantSettingsCommandValidator()]);

        var outOfRangePolicyCurrent = await currentBehavior.Handle(
            new UpdateCurrentTenantSettingsCommand(PasswordExpiryDays: 0, PasswordMinLength: 999),
            () =>
                currentHandler.Handle(
                    new UpdateCurrentTenantSettingsCommand(
                        PasswordExpiryDays: 0,
                        PasswordMinLength: 999
                    ),
                    CancellationToken.None
                ),
            CancellationToken.None
        );
        outOfRangePolicyCurrent.IsFailure.Should().BeTrue();
        outOfRangePolicyCurrent.Error.Code.Should().Be("Identity.SecurityPolicyMutationForbidden");
        outOfRangePolicyCurrent.Error.Type.Should().Be(ErrorType.Forbidden);

        var mixedInvalidAuditAndPolicy = await currentBehavior.Handle(
            new UpdateCurrentTenantSettingsCommand(AuditRetentionDays: 0, PasswordExpiryDays: 0),
            () =>
                currentHandler.Handle(
                    new UpdateCurrentTenantSettingsCommand(
                        AuditRetentionDays: 0,
                        PasswordExpiryDays: 0
                    ),
                    CancellationToken.None
                ),
            CancellationToken.None
        );
        mixedInvalidAuditAndPolicy.IsFailure.Should().BeTrue();
        mixedInvalidAuditAndPolicy
            .Error.Code.Should()
            .Be("Identity.SecurityPolicyMutationForbidden");

        var pureInvalidAudit = await currentBehavior.Handle(
            new UpdateCurrentTenantSettingsCommand(AuditRetentionDays: 0),
            () =>
                currentHandler.Handle(
                    new UpdateCurrentTenantSettingsCommand(AuditRetentionDays: 0),
                    CancellationToken.None
                ),
            CancellationToken.None
        );
        pureInvalidAudit.IsFailure.Should().BeTrue();
        pureInvalidAudit.Error.Type.Should().Be(ErrorType.Validation);

        var platformCaller = FakeCurrentUser
            .SystemProtectedAdmin()
            .WithId(Guid.NewGuid())
            .WithPermissions("tenants.update");
        var tenantHandler = new UpdateTenantSettingsCommandHandler(
            tenantRepo,
            idEnc,
            dataScope,
            uow,
            Substitute.For<AstraFlow.Mediator.IPublisher>(),
            platformCaller,
            CreateLocalizer()
        );
        var tenantBehavior = new Core.Application.Behaviors.ValidationBehavior<
            UpdateTenantSettingsCommand,
            Result
        >([new UpdateTenantSettingsCommandValidator()]);
        var tenantCmd = new UpdateTenantSettingsCommand(
            idEnc.Encrypt(tenantId),
            LoginLockoutThreshold: 999,
            PasswordMinLength: 2
        );
        var tenantPolicyRefused = await tenantBehavior.Handle(
            tenantCmd,
            () => tenantHandler.Handle(tenantCmd, CancellationToken.None),
            CancellationToken.None
        );
        tenantPolicyRefused.IsFailure.Should().BeTrue();
        tenantPolicyRefused.Error.Code.Should().Be("Identity.SecurityPolicyMutationForbidden");
        tenantPolicyRefused.Error.Type.Should().Be(ErrorType.Forbidden);

        // #4933207314: Mixed security policy + invalid branding/quota/URL payload STILL returns 403 policy redirect (not 422)
        var mixedCurrentCmd = new UpdateCurrentTenantSettingsCommand(
            PrimaryColor: "red",
            LogoUrl: "http://insecure.example.com/logo.png",
            AuditRetentionDays: 1,
            PasswordExpiryDays: 30
        );
        var mixedCurrentRes = await currentBehavior.Handle(
            mixedCurrentCmd,
            () => currentHandler.Handle(mixedCurrentCmd, CancellationToken.None),
            CancellationToken.None
        );
        mixedCurrentRes.IsFailure.Should().BeTrue();
        mixedCurrentRes.Error.Code.Should().Be("Identity.SecurityPolicyMutationForbidden");
        mixedCurrentRes.Error.Type.Should().Be(ErrorType.Forbidden);

        var mixedTenantCmd = new UpdateTenantSettingsCommand(
            idEnc.Encrypt(tenantId),
            PrimaryColor: "red",
            LogoUrl: "http://insecure.example.com/logo.png",
            AuditRetentionDays: 1,
            PasswordExpiryDays: 30
        );
        var mixedTenantRes = await tenantBehavior.Handle(
            mixedTenantCmd,
            () => tenantHandler.Handle(mixedTenantCmd, CancellationToken.None),
            CancellationToken.None
        );
        mixedTenantRes.IsFailure.Should().BeTrue();
        mixedTenantRes.Error.Code.Should().Be("Identity.SecurityPolicyMutationForbidden");
        mixedTenantRes.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    public async Task RegisteredMediatorPipeline_RejectsDeprecatedPolicyFieldsWithoutDemandingSudo_WhileKeepingSudoForAuditAndPolicyRoutes()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        var idEnc = CreatePassthroughEncryption();

        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(adminId)
            .ForTenant(tenantId)
            .WithPermissions(
                "tenant_settings.update",
                "tenants.update",
                "tenant_security_policy.update"
            );
        var tenantSettings = new TenantSettings { TenantId = tenantId };
        tenantSettings.AdvanceRowVersion();
        var tenant = new Tenant
        {
            Id = tenantId,
            Code = "MED",
            Name = "Mediator Tenant",
            IsActive = true,
            Settings = tenantSettings,
        };
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.GetByIdWithSettingsAsync(tenantId, Arg.Any<CancellationToken>()).Returns(tenant);
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns([tenantId]);
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var customRepo = Substitute.For<ICustomizationRepository>();
        var evaluator = Substitute.For<ISovereignAccountSecurityEvaluator>();
        evaluator
            .EvaluateIpAllowlistAsync(adminId, Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns((true, null));
        var sudo = Substitute.For<ISudoService>();
        sudo.ValidateCurrentSessionElevationAsync(
                adminId,
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new SudoValidationOutcome(
                    false,
                    "Identity.SudoRequired",
                    "Sudo step-up is required.",
                    null,
                    null
                )
            );

        var restrictedFieldsResolver = Substitute.For<IRestrictedFieldsResolver>();
        restrictedFieldsResolver
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase));

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(CreateLocalizer());
        services.AddSingleton<IIdEncryptionService>(idEnc);
        services.AddSingleton<ICurrentUser>(caller);
        services.AddSingleton<ITenantRepository>(tenantRepo);
        services.AddSingleton<ICustomizationRepository>(customRepo);
        services.AddSingleton<IDataScopeService>(dataScope);
        services.AddSingleton<IIdentityUnitOfWork>(uow);
        services.AddSingleton<IHttpContextAccessor>(new HttpContextAccessor());
        services.AddSingleton<IIdempotencyContext>(new IdempotencyContext());
        services.AddSingleton(Substitute.For<IAuditService>());
        services.AddSingleton(Substitute.For<ICacheService>());
        services.AddSingleton(Substitute.For<IFeatureChecker>());
        services.AddSingleton(restrictedFieldsResolver);
        services.AddSingleton(Substitute.For<IFieldRestrictionQuery>());
        services.AddIdentityApplication();
        services.AddSingleton<ISovereignAccountSecurityEvaluator>(evaluator);
        services.AddSingleton<ISudoService>(sudo);
        services.AddCoreApplication(null, typeof(Identity.Application.DependencyInjection));

        await using var sp = services.BuildServiceProvider();
        using var scope = sp.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        // General endpoints must return 403 Identity.SecurityPolicyMutationForbidden even without Sudo
        var currentPolicyRes = await sender.Send(
            new UpdateCurrentTenantSettingsCommand(PasswordExpiryDays: 0)
        );
        currentPolicyRes.IsFailure.Should().BeTrue();
        currentPolicyRes.Error.Code.Should().Be("Identity.SecurityPolicyMutationForbidden");

        var targetedPolicyRes = await sender.Send(
            new UpdateTenantSettingsCommand(idEnc.Encrypt(tenantId), PasswordExpiryDays: 0)
        );
        targetedPolicyRes.IsFailure.Should().BeTrue();
        targetedPolicyRes.Error.Code.Should().Be("Identity.SecurityPolicyMutationForbidden");

        // Cross-tenant unauthorized target returns NotFound before disclosing policy redirect
        var crossTenantRes = await sender.Send(
            new UpdateTenantSettingsCommand(idEnc.Encrypt(otherTenantId), PasswordExpiryDays: 0)
        );
        crossTenantRes.IsFailure.Should().BeTrue();
        crossTenantRes.Error.Code.Should().Be(ErrorCodes.NotFound);

        // Allowed general-settings audit control and dedicated policy endpoint still require Sudo
        var auditSudoRes = await sender.Send(
            new UpdateCurrentTenantSettingsCommand(AuditEnabled: false)
        );
        auditSudoRes.IsFailure.Should().BeTrue();
        auditSudoRes.Error.Code.Should().Be("Identity.SudoRequired");

        var dedicatedSudoRes = await sender.Send(
            new UpdateCurrentTenantSecurityPolicyCommand(
                PasswordExpiryDays: 90,
                RowVersion: tenant.Settings.RowVersion
            )
        );
        dedicatedSudoRes.IsFailure.Should().BeTrue();
        dedicatedSudoRes.Error.Code.Should().Be("Identity.SudoRequired");
    }

    [Fact]
    public async Task CustomizationHardening_LegacyWhitelist_ThemeOversize_NewlineColor_DossierSize_AndMembershipQuotaGuard()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var homeTenantId = Guid.NewGuid();

        // 1. UpdateCurrentAdminSettings accepts legacy {"allowedPaths":["colorTheme"]} whitelist format
        var admin = new Admin
        {
            Id = adminId,
            TenantId = tenantId,
            Email = "admin@legacy.org",
            Username = "legacy_admin",
            PasswordHash = "h",
        };
        var adminRepo = Substitute.For<IAdminRepository>();
        adminRepo.GetByIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        adminRepo
            .GetByIdTrackedIgnoreFiltersAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(admin);
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .GetByIdWithSettingsReadOnlyAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = tenantId,
                    Code = "LEG",
                    Name = "Legacy Tenant",
                    Settings = new TenantSettings
                    {
                        TenantId = tenantId,
                        AllowAdminThemeOverride = true,
                        AllowedAdminSettingsJson = """{"allowedPaths":["colorTheme"]}""",
                    },
                }
            );
        var uow = Substitute.For<IIdentityUnitOfWork>();
        uow.ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result<Guid>>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.Arg<Func<CancellationToken, Task<Result<Guid>>>>()(ci.Arg<CancellationToken>())
            );
        var caller = FakeCurrentUser.Authenticated().WithId(adminId).ForTenant(tenantId);
        var adminSettingsHandler = new UpdateCurrentAdminSettingsCommandHandler(
            adminRepo,
            uow,
            caller,
            CreateLocalizer(),
            tenantRepo
        );

        var legacyDisallowed = await adminSettingsHandler.Handle(
            new UpdateCurrentAdminSettingsCommand("""{"compactMode":true}"""),
            CancellationToken.None
        );
        legacyDisallowed.IsFailure.Should().BeTrue();
        legacyDisallowed.Error.Code.Should().Be(ErrorCodes.Forbidden);

        var legacyAllowed = await adminSettingsHandler.Handle(
            new UpdateCurrentAdminSettingsCommand("""{"colorTheme":"emerald"}"""),
            CancellationToken.None
        );
        legacyAllowed.IsSuccess.Should().BeTrue();

        // 2. DashboardThemeJsonValidator.TryValidateStrict enforces 200-char text limits (200 pass, 201 fail)
        var allowedLogo = $$$"""{"logoText":"{{{new string('x', 200)}}}"}""";
        var strictAllowedRes = DashboardThemeJsonValidator.TryValidateStrict(allowedLogo);
        strictAllowedRes.IsValid.Should().BeTrue();
        var oversizedLogo = $$$"""{"logoText":"{{{new string('x', 201)}}}"}""";
        var strictOversizeRes = DashboardThemeJsonValidator.TryValidateStrict(oversizedLogo);
        strictOversizeRes.IsValid.Should().BeFalse();

        // 3. Color validators reject trailing LF (#12AB34\n)
        new UpdateCurrentTenantSettingsCommandValidator()
            .Validate(new UpdateCurrentTenantSettingsCommand(PrimaryColor: "#12AB34\n"))
            .IsValid.Should()
            .BeFalse();
        new UpdateTenantSettingsCommandValidator()
            .Validate(new UpdateTenantSettingsCommand("enc-id", SecondaryColor: "#12AB34\n"))
            .IsValid.Should()
            .BeFalse();
        new UpdateSystemSettingsCommandValidator()
            .Validate(new UpdateSystemSettingsCommand(DefaultPrimaryColor: "#12AB34\n"))
            .IsValid.Should()
            .BeFalse();

        // 4. UpdateAccountDossierCommandHandler rejects AdminSettingsJson expanding > 10,000 chars after escaping
        var expandingTitle = new string('&', 1900);
        var dossierPayload = $$$"""{"greeting":{"title":"{{{expandingTitle}}}"}}""";
        dossierPayload.Length.Should().BeLessThan(10000);
        var dossierHandler = new UpdateAccountDossierCommandHandler(
            adminRepo,
            uow,
            Substitute.For<IAuditService>(),
            CreateLocalizer(),
            currentUser: caller
        );
        var dossierTooLong = await dossierHandler.Handle(
            new UpdateAccountDossierCommand(
                adminId,
                FirstName: null,
                LastName: null,
                PhoneNumber: null,
                AdminSettingsJson: dossierPayload
            ),
            CancellationToken.None
        );
        dossierTooLong.IsFailure.Should().BeTrue();
        dossierTooLong.Error.Code.Should().Be(ErrorCodes.ValidationFailed);

        // 5. Membership context (ClaimTenantId=homeTenantId, EffectiveTenantId=tenantId) cannot edit platform-owned quotas on tenantId
        var idEnc = CreatePassthroughEncryption();
        var scopeSvc = Substitute.For<IDataScopeService>();
        scopeSvc
            .GetAccessibleTenantIdsAsync("tenants.update", Arg.Any<CancellationToken>())
            .Returns([tenantId]);
        var membershipCaller = Substitute.For<ICurrentUser>();
        membershipCaller.Id.Returns(adminId);
        membershipCaller.IsAuthenticated.Returns(true);
        membershipCaller.IsMembershipContext.Returns(true);
        membershipCaller.ClaimTenantId.Returns(homeTenantId);
        membershipCaller.EffectiveTenantId.Returns(tenantId);
        membershipCaller.TenantId.Returns(tenantId);
        membershipCaller.HasPermission("tenants.update").Returns(true);
        membershipCaller.CanAccessTenant(tenantId).Returns(true);

        var targetTenant = new Tenant
        {
            Id = tenantId,
            Code = "MEM",
            Name = "Member Target",
            Settings = new TenantSettings { TenantId = tenantId, MaxAdmins = 5 },
        };
        tenantRepo
            .GetByIdWithSettingsAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(targetTenant);
        var membershipHandler = new UpdateTenantSettingsCommandHandler(
            tenantRepo,
            idEnc,
            scopeSvc,
            uow,
            Substitute.For<IPublisher>(),
            membershipCaller,
            CreateLocalizer()
        );
        var membershipQuotaAttempt = await membershipHandler.Handle(
            new UpdateTenantSettingsCommand(idEnc.Encrypt(tenantId), MaxAdmins: 999),
            CancellationToken.None
        );
        membershipQuotaAttempt.IsFailure.Should().BeTrue();
        membershipQuotaAttempt.Error.Code.Should().Be(ErrorCodes.Forbidden);
        targetTenant.Settings.MaxAdmins.Should().Be(5);
    }

    [Fact]
    public async Task CustomizationAndPolicyHardening_InheritedSettingsMaterialization_AllowedPathsObject_DossierPolicy_AndSafeModeReadElevation()
    {
        var parentId = Guid.NewGuid();
        var childId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var parentSettings = new TenantSettings
        {
            TenantId = parentId,
            PasswordMinLength = 12,
            Require2FA = true,
        };
        parentSettings.AdvanceRowVersion();
        var parentTenant = new Tenant
        {
            Id = parentId,
            Code = "PAR",
            Name = "Parent",
            Settings = parentSettings,
        };
        parentTenant.AdvanceRowVersion();
        var parentRv = parentTenant.RowVersion.ToArray();

        var childTenant = new Tenant
        {
            Id = childId,
            ParentTenantId = parentId,
            Code = "CHD",
            Name = "Child",
            Settings = null,
        };
        childTenant.AdvanceRowVersion();
        var childRv = childTenant.RowVersion.ToArray();

        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .GetByIdWithSettingsAsync(childId, Arg.Any<CancellationToken>())
            .Returns(childTenant);
        tenantRepo
            .GetByIdWithSettingsReadOnlyAsync(parentId, Arg.Any<CancellationToken>())
            .Returns(parentTenant);

        // 1. Child tenant inheriting parent policy materializes local TenantSettings on first policy write without mutating tenant/parent RowVersion
        var childCaller = FakeCurrentUser
            .Authenticated()
            .WithId(adminId)
            .ForTenant(childId)
            .WithPermissions("tenant_security_policy.update");
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var currentPolicyRes = await new UpdateCurrentTenantSecurityPolicyCommandHandler(
            tenantRepo,
            childCaller,
            uow,
            CreateLocalizer()
        ).Handle(
            new UpdateCurrentTenantSecurityPolicyCommand(
                PasswordMinLength: 14,
                RowVersion: childRv
            ),
            CancellationToken.None
        );
        currentPolicyRes.IsSuccess.Should().BeTrue();
        childTenant.Settings.Should().NotBeNull();
        childTenant.Settings!.PasswordMinLength.Should().Be(14);
        childTenant
            .Settings.Require2FA.Should()
            .BeTrue("inherited ancestor baseline fields must be preserved");
        childTenant.RowVersion.Should().Equal(childRv);
        parentTenant.RowVersion.Should().Equal(parentRv);

        // Named-tenant route also supports first local write when Settings was inherited
        childTenant.Settings = null;
        var namedScope = Substitute.For<IDataScopeService>();
        namedScope
            .GetAccessibleTenantIdsAsync(
                "tenant_security_policy.update",
                Arg.Any<CancellationToken>()
            )
            .Returns([childId]);
        var platformPolicyRes = await new UpdateTenantSecurityPolicyCommandHandler(
            tenantRepo,
            namedScope,
            uow,
            FakeCurrentUser
                .SystemProtectedAdmin()
                .WithId(adminId)
                .WithPermissions("tenant_security_policy.update"),
            CreateLocalizer()
        ).Handle(
            new UpdateTenantSecurityPolicyCommand(
                childId,
                PasswordMinLength: 15,
                RowVersion: childRv
            ),
            CancellationToken.None
        );
        platformPolicyRes.IsSuccess.Should().BeTrue();
        childTenant.Settings.Should().NotBeNull();
        childTenant.Settings!.PasswordMinLength.Should().Be(15);
        childTenant.Settings.Require2FA.Should().BeTrue();

        // 2. Both settings writers accept documented {"allowedPaths":[...]} object format and reject unpermitted extra keys
        var idEnc = CreatePassthroughEncryption();
        var allowedScope = Substitute.For<IDataScopeService>();
        allowedScope
            .GetAccessibleTenantIdsAsync("tenants.update", Arg.Any<CancellationToken>())
            .Returns([childId]);
        allowedScope
            .GetAccessibleTenantIdsAsync("tenants.view", Arg.Any<CancellationToken>())
            .Returns([childId]);
        allowedScope
            .GetAccessibleTenantIdsAsync(
                "tenant_security_policy.update",
                Arg.Any<CancellationToken>()
            )
            .Returns([childId]);
        var settingsTenant = new Tenant
        {
            Id = childId,
            Code = "SET",
            Name = "Settings",
            Settings = new TenantSettings { TenantId = childId },
        };
        tenantRepo
            .GetByIdWithSettingsAsync(childId, Arg.Any<CancellationToken>())
            .Returns(settingsTenant);

        var currentSettingsRes = await new UpdateCurrentTenantSettingsCommandHandler(
            tenantRepo,
            Substitute.For<ICustomizationRepository>(),
            FakeCurrentUser
                .Authenticated()
                .WithId(adminId)
                .ForTenant(childId)
                .WithPermissions("tenant_settings.update"),
            uow,
            CreateLocalizer()
        ).Handle(
            new UpdateCurrentTenantSettingsCommand(
                AllowedAdminSettingsJson: """{"allowedPaths":["colorTheme","greeting.title"]}"""
            ),
            CancellationToken.None
        );
        currentSettingsRes.IsSuccess.Should().BeTrue();
        settingsTenant
            .Settings.AllowedAdminSettingsJson.Should()
            .Be("""{"allowedPaths":["colorTheme","greeting.title"]}""");

        var byIdExtraKeyErr = await new UpdateTenantSettingsCommandHandler(
            tenantRepo,
            idEnc,
            allowedScope,
            uow,
            Substitute.For<IPublisher>(),
            FakeCurrentUser
                .SystemProtectedAdmin()
                .WithId(adminId)
                .WithPermissions("tenants.update"),
            CreateLocalizer()
        ).Handle(
            new UpdateTenantSettingsCommand(
                idEnc.Encrypt(childId),
                AllowedAdminSettingsJson: """{"allowedPaths":["colorTheme"],"extra":true}"""
            ),
            CancellationToken.None
        );
        byIdExtraKeyErr.IsFailure.Should().BeTrue();
        byIdExtraKeyErr.Error.Code.Should().Be(ErrorCodes.ValidationFailed);

        var byIdObjectOk = await new UpdateTenantSettingsCommandHandler(
            tenantRepo,
            idEnc,
            allowedScope,
            uow,
            Substitute.For<IPublisher>(),
            FakeCurrentUser
                .SystemProtectedAdmin()
                .WithId(adminId)
                .WithPermissions("tenants.update"),
            CreateLocalizer()
        ).Handle(
            new UpdateTenantSettingsCommand(
                idEnc.Encrypt(childId),
                AllowedAdminSettingsJson: """{"allowedPaths":["greeting.title"]}"""
            ),
            CancellationToken.None
        );
        byIdObjectOk.IsSuccess.Should().BeTrue();

        // 3. Nested dotted paths work in UpdateCurrentAdminSettingsCommandHandler & UpdateAccountDossierCommandHandler
        var admin = new Admin
        {
            Id = adminId,
            TenantId = childId,
            Email = "nested@club.org",
            Username = "nested_admin",
            PasswordHash = "h",
        };
        var adminRepo = Substitute.For<IAdminRepository>();
        adminRepo.GetByIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        adminRepo
            .GetByIdTrackedIgnoreFiltersAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(admin);
        var nestedPolicyTenant = new Tenant
        {
            Id = childId,
            Code = "NEST",
            Name = "Nested",
            Settings = new TenantSettings
            {
                TenantId = childId,
                AllowAdminThemeOverride = true,
                AllowedAdminSettingsJson = """{"allowedPaths":["greeting.title"]}""",
            },
        };
        tenantRepo
            .GetByIdWithSettingsReadOnlyAsync(childId, Arg.Any<CancellationToken>())
            .Returns(nestedPolicyTenant);

        var adminHandler = new UpdateCurrentAdminSettingsCommandHandler(
            adminRepo,
            uow,
            FakeCurrentUser.Authenticated().WithId(adminId).ForTenant(childId),
            CreateLocalizer(),
            tenantRepo
        );
        (
            await adminHandler.Handle(
                new UpdateCurrentAdminSettingsCommand("""{"greeting":{"title":"Welcome"}}"""),
                CancellationToken.None
            )
        )
            .IsSuccess.Should()
            .BeTrue();
        var badNested = await adminHandler.Handle(
            new UpdateCurrentAdminSettingsCommand("""{"greeting":{"font":"mono"}}"""),
            CancellationToken.None
        );
        badNested.IsFailure.Should().BeTrue();
        badNested.Error.Code.Should().Be(ErrorCodes.Forbidden);

        // UpdateAccountDossier enforces AllowAdminThemeOverride, feature flag, and AllowedAdminSettingsJson
        var fc = Substitute.For<IFeatureChecker>();
        fc.IsEnabledAsync(
                childId,
                "Identity.DashboardBuilder.AdminOverride.Enabled",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        var dossierHandler = new UpdateAccountDossierCommandHandler(
            adminRepo,
            uow,
            Substitute.For<IAuditService>(),
            CreateLocalizer(),
            currentUser: FakeCurrentUser.Authenticated().WithId(adminId).ForTenant(childId),
            tenantRepository: tenantRepo,
            featureChecker: fc
        );

        var dossierDisallowed = await dossierHandler.Handle(
            new UpdateAccountDossierCommand(
                adminId,
                FirstName: null,
                LastName: null,
                PhoneNumber: null,
                AdminSettingsJson: """{"compactMode":true}"""
            ),
            CancellationToken.None
        );
        dossierDisallowed.IsFailure.Should().BeTrue();
        dossierDisallowed.Error.Code.Should().Be(ErrorCodes.Forbidden);

        nestedPolicyTenant.Settings.AllowAdminThemeOverride = false;
        var dossierDisabled = await dossierHandler.Handle(
            new UpdateAccountDossierCommand(
                adminId,
                FirstName: null,
                LastName: null,
                PhoneNumber: null,
                AdminSettingsJson: """{"greeting":{"title":"Blocked"}}"""
            ),
            CancellationToken.None
        );
        dossierDisabled.IsFailure.Should().BeTrue();
        dossierDisabled.Error.Code.Should().Be(ErrorCodes.Forbidden);

        nestedPolicyTenant.Settings.AllowAdminThemeOverride = true;
        var dossierAllowed = await dossierHandler.Handle(
            new UpdateAccountDossierCommand(
                adminId,
                FirstName: null,
                LastName: null,
                PhoneNumber: null,
                AdminSettingsJson: """{"greeting":{"title":"Allowed"}}"""
            ),
            CancellationToken.None
        );
        dossierAllowed.IsSuccess.Should().BeTrue();

        // 4. Delegated settings/policy access refuses PAT, API key, impersonation, client users, and all_tenants ScopeOverride without ScopeGrant
        var patCaller = Substitute.For<ICurrentUser>();
        patCaller.IsAuthenticated.Returns(true);
        patCaller.IsAdmin.Returns(true);
        patCaller.IsPersonalAccessToken.Returns(true);
        patCaller.HasPermission("tenants.view").Returns(true);
        patCaller.HasPermission("tenant_security_policy.update").Returns(true);

        var apiKeyCaller = Substitute.For<ICurrentUser>();
        apiKeyCaller.IsAuthenticated.Returns(true);
        apiKeyCaller.IsAdmin.Returns(true);
        apiKeyCaller.GetClaim("auth_method").Returns("api_key");
        apiKeyCaller.HasPermission("tenants.view").Returns(true);
        apiKeyCaller.HasPermission("tenant_security_policy.update").Returns(true);

        var impersonatingCaller = Substitute.For<ICurrentUser>();
        impersonatingCaller.IsAuthenticated.Returns(true);
        impersonatingCaller.IsAdmin.Returns(true);
        impersonatingCaller.IsImpersonating.Returns(true);
        impersonatingCaller.HasPermission("tenants.view").Returns(true);
        impersonatingCaller.HasPermission("tenant_security_policy.update").Returns(true);

        var clientCaller = FakeCurrentUser
            .Authenticated()
            .WithId(adminId)
            .WithPermissions("tenants.view", "tenant_security_policy.update")
            .AsClientUser();

        var permScopeBypassAttempt = Substitute.For<ICurrentUser>();
        permScopeBypassAttempt.Id.Returns(adminId);
        permScopeBypassAttempt.IsAuthenticated.Returns(true);
        permScopeBypassAttempt.IsAdmin.Returns(true);
        permScopeBypassAttempt.HasPermission("tenants.view").Returns(true);
        permScopeBypassAttempt.HasPermission("tenant_security_policy.update").Returns(true);
        permScopeBypassAttempt.PermissionScopes.Returns(
            new Dictionary<string, string>
            {
                ["tenants.view"] = DataScope.AllTenants,
                ["tenant_security_policy.update"] = DataScope.AllTenants,
            }
        );
        var realDataScope = new DataScopeService(permScopeBypassAttempt);
        var secPolicyStub = Substitute.For<ISecurityPolicyService>();
        secPolicyStub
            .GetEffectivePolicyAsync(childId, Arg.Any<CancellationToken>())
            .Returns(
                new EffectiveSecurityPolicyDto(
                    childId,
                    new PasswordPolicyDto(8, 128, true, false, true, false, null, 5, false),
                    new LockoutPolicyDto(5, 15),
                    new MfaPolicyDto(false),
                    new SessionPolicyDto(15, 7, 60, null),
                    new VerificationPolicyDto(5, 15, 3, 60, 5, 15)
                )
            );

        // Positive control: an interactive platform admin with qualifying scope reaches both read and policy write
        var isolatedTargetRepo = Substitute.For<ITenantRepository>();
        isolatedTargetRepo
            .GetByIdWithSettingsAsync(childId, Arg.Any<CancellationToken>())
            .Returns(childTenant);
        var eligibleAdmin = FakeCurrentUser
            .Authenticated()
            .WithId(adminId)
            .WithPermissions("tenants.view", "tenant_security_policy.update");

        var positiveRead = await new GetTenantSettingsQueryHandler(
            isolatedTargetRepo,
            secPolicyStub,
            idEnc,
            allowedScope,
            eligibleAdmin,
            CreateLocalizer()
        ).Handle(new GetTenantSettingsQuery(idEnc.Encrypt(childId)), CancellationToken.None);
        positiveRead.IsSuccess.Should().BeTrue();
        positiveRead.Value!.RowVersion.Should().NotBeNullOrEmpty();

        var positiveWrite = await new UpdateTenantSecurityPolicyCommandHandler(
            isolatedTargetRepo,
            allowedScope,
            uow,
            eligibleAdmin,
            CreateLocalizer()
        ).Handle(
            new UpdateTenantSecurityPolicyCommand(
                childId,
                PasswordMinLength: 14,
                RowVersion: positiveRead.Value.RowVersion
            ),
            CancellationToken.None
        );
        positiveWrite.IsSuccess.Should().BeTrue();

        isolatedTargetRepo.ClearReceivedCalls();

        foreach (
            var blockedCaller in new ICurrentUser[]
            {
                patCaller,
                apiKeyCaller,
                impersonatingCaller,
                clientCaller,
                permScopeBypassAttempt,
            }
        )
        {
            var effectiveScope = ReferenceEquals(blockedCaller, permScopeBypassAttempt)
                ? (IDataScopeService)realDataScope
                : allowedScope;
            (
                await new GetTenantSettingsQueryHandler(
                    isolatedTargetRepo,
                    secPolicyStub,
                    idEnc,
                    effectiveScope,
                    blockedCaller,
                    CreateLocalizer()
                ).Handle(new GetTenantSettingsQuery(idEnc.Encrypt(childId)), CancellationToken.None)
            )
                .Error!.Code.Should()
                .Be(ErrorCodes.NotFound);

            (
                await new UpdateTenantSecurityPolicyCommandHandler(
                    isolatedTargetRepo,
                    effectiveScope,
                    uow,
                    blockedCaller,
                    CreateLocalizer()
                ).Handle(
                    new UpdateTenantSecurityPolicyCommand(
                        childId,
                        PasswordMinLength: 14,
                        RowVersion: positiveRead.Value.RowVersion
                    ),
                    CancellationToken.None
                )
            )
                .Error!.Code.Should()
                .Be(ErrorCodes.NotFound);
        }

        await isolatedTargetRepo
            .DidNotReceive()
            .GetByIdWithSettingsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());

        // 5. ToggleSafeMode opens PlatformCrossTenant RLS elevation BEFORE loading target tenant
        var callSequence = new List<string>();
        var elevationSpy = Substitute.For<Core.Application.RowLevelSecurity.IRlsElevationScope>();
        elevationSpy
            .Begin(
                Core.Domain.RowLevelSecurity.RlsElevationReason.PlatformCrossTenant,
                Arg.Any<string>()
            )
            .Returns(_ =>
            {
                callSequence.Add("elevate");
                return Substitute.For<IDisposable>();
            });
        var safeRepo = Substitute.For<ITenantRepository>();
        safeRepo
            .GetByIdWithSettingsAsync(childId, Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                callSequence.Add("read");
                return new Tenant
                {
                    Id = childId,
                    Code = "SAFE",
                    Name = "Safe",
                    Settings = new TenantSettings { TenantId = childId },
                };
            });
        var safeRes = await new ToggleSafeModeCommandHandler(
            safeRepo,
            Substitute.For<ICustomizationRepository>(),
            idEnc,
            uow,
            FakeCurrentUser
                .SystemProtectedAdmin()
                .WithId(adminId)
                .WithPermissions("system_settings.update"),
            CreateLocalizer(),
            elevationSpy
        ).Handle(new ToggleSafeModeCommand(idEnc.Encrypt(childId), true), CancellationToken.None);
        safeRes.IsSuccess.Should().BeTrue();
        callSequence.Should().Equal("elevate", "read");
    }
}

using System.Security.Claims;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.Commands.Tenant;
using Identity.Application.DTOs.Auth;
using Identity.Application.Options;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Identity.Infrastructure.Settings;
using AstraFlow.Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests.Auth;

/// <summary>
/// Regression tests verifying entitlement/policy consistency (<c>SESS-02</c>, <c>SESS-03</c>)
/// and Sudo step-up factor-upgrade re-validation (<c>SUDO-01</c>).
/// </summary>
public sealed class SudoStepUpAndEntitlementDeadlockTests
{
    private static ILocalizer CreateLocalizer()
    {
        var l = Substitute.For<ILocalizer>();
        l[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        l[Arg.Any<string>(), Arg.Any<object[]>()].Returns(ci => ci.Arg<string>());
        return l;
    }

    [Fact]
    public async Task TenantSettingsUpdate_ShouldRejectRequire2FA_WhenIdentity2FaFeatureDisabled()
    {
        var tenantId = Guid.NewGuid();
        var tenant = new Tenant
        {
            Id = tenantId,
            Name = "Starter",
            Code = "starter",
            Settings = new TenantSettings { TenantId = tenantId, Require2FA = false },
        };
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.GetByIdWithSettingsAsync(tenantId, Arg.Any<CancellationToken>()).Returns(tenant);
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);

        var features = Substitute.For<IFeatureChecker>();
        features
            .IsEnabledAsync(tenantId, "Identity.2FA.Enabled", Arg.Any<CancellationToken>())
            .Returns(false);

        var currentHandler = new UpdateCurrentTenantSettingsCommandHandler(
            tenantRepo,
            Substitute.For<ICustomizationRepository>(),
            currentUser,
            uow,
            CreateLocalizer(),
            features
        );
        var currentRes = await currentHandler.Handle(
            new UpdateCurrentTenantSettingsCommand(Require2FA: true),
            CancellationToken.None
        );
        currentRes.IsFailure.Should().BeTrue();
        currentRes.Error.Type.Should().Be(ErrorType.Validation);
        currentRes.Error.Code.Should().Be(ErrorCodes.FeatureDisabled);

        var drillCurrent = Substitute.For<ICurrentUser>();
        drillCurrent.HasPermission("tenants.update").Returns(true);
        drillCurrent.CanAccessTenant(tenantId).Returns(true);
        var idEnc = Substitute.For<IIdEncryptionService>();
        idEnc.TryDecrypt("enc-t").Returns(tenantId);
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("tenants.update", Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)null);

        var drillHandler = new UpdateTenantSettingsCommandHandler(
            tenantRepo,
            idEnc,
            dataScope,
            uow,
            Substitute.For<IPublisher>(),
            drillCurrent,
            CreateLocalizer(),
            features
        );
        var drillRes = await drillHandler.Handle(
            new UpdateTenantSettingsCommand("enc-t", Require2FA: true),
            CancellationToken.None
        );
        drillRes.IsFailure.Should().BeTrue();
        drillRes.Error.Type.Should().Be(ErrorType.Validation);
        drillRes.Error.Code.Should().Be(ErrorCodes.FeatureDisabled);
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SecurityPolicyService_ShouldFailSafeRequire2FaToFalse_AndLogWarning_WhenFeatureDisabled()
    {
        var tenantId = Guid.NewGuid();
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .GetByIdWithSettingsReadOnlyAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = tenantId,
                    Code = "legacy",
                    Name = "Legacy",
                    Settings = new TenantSettings { TenantId = tenantId, Require2FA = true },
                }
            );
        var features = Substitute.For<IFeatureChecker>();
        features
            .IsEnabledAsync(tenantId, "Identity.2FA.Enabled", Arg.Any<CancellationToken>())
            .Returns(false);
        var logger = Substitute.For<ILogger<SecurityPolicyService>>();

        var svc = new SecurityPolicyService(
            tenantRepo,
            features,
            Microsoft.Extensions.Options.Options.Create(new SecurityOptions()),
            Microsoft.Extensions.Options.Options.Create(new JwtOptions()),
            Microsoft.Extensions.Options.Options.Create(new VerificationSettings()),
            logger
        );

        var policy = await svc.GetEffectivePolicyAsync(tenantId, CancellationToken.None);

        policy.Mfa.Require2FA.Should().BeFalse();
        logger.ReceivedWithAnyArgs().Log(
            LogLevel.Warning,
            Arg.Any<EventId>(),
            Arg.Any<object>(),
            Arg.Any<Exception?>(),
            Arg.Any<Func<object, Exception?, string>>()
        );
    }

    [Fact]
    public async Task Enable2FACommand_ShouldNotRequireFeatureBehavior_AndAllowPlatformSuperAdmin()
    {
        typeof(Enable2FACommand).IsAssignableTo(typeof(IRequireFeature)).Should().BeFalse();

        var adminId = Guid.NewGuid();
        var admin = new Admin
        {
            Id = adminId,
            Username = "platform.ops",
            Email = "platform.ops@scripe.test",
            TenantId = null,
            IsSuperAdmin = false,
            IsActive = true,
        };
        var adminRepo = Substitute.For<IAdminRepository>();
        adminRepo.GetByIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        var tfa = Substitute.For<ITfaService>();
        tfa.GenerateSetupInfo(admin.Username, Arg.Any<string>())
            .Returns(new TfaSetupResult("SECRET", "qr-uri", "SECRET"));
        tfa.GenerateBackupCodes(10).Returns(["C1", "C2"]);
        tfa.HashBackupCode(Arg.Any<string>()).Returns("HASH");
        var features = Substitute.For<IFeatureChecker>();

        var handler = new Enable2FACommandHandler(
            adminRepo,
            tfa,
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IAuditService>(),
            CreateLocalizer(),
            features
        );
        var result = await handler.Handle(new Enable2FACommand(adminId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await features
            .DidNotReceiveWithAnyArgs()
            .IsEnabledAsync(default, default!, default);
    }

    [Fact]
    public async Task SudoValidation_ShouldRefuseDowngradedPasswordTicket_AfterPasskeyOrRequire2FaUpgrade()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var admin = new Admin
        {
            Id = adminId,
            TenantId = tenantId,
            Username = "sudo.upgrade",
            PasswordHash = "pw-hash",
            IsActive = true,
            IsTwoFactorEnabled = false,
            TwoFactorSecret = null,
        };
        var passkeys = new List<AdminPasskey>();
        var cache = new MemoryDistributedCache(
            Microsoft.Extensions.Options.Options.Create(new MemoryDistributedCacheOptions())
        );
        var adminRepo = Substitute.For<IAdminRepository>();
        adminRepo.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        var passkeyRepo = Substitute.For<IAdminPasskeyRepository>();
        passkeyRepo.GetByAdminIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(_ => passkeys);
        var tenantRepo = Substitute.For<ITenantRepository>();
        var tenant = new Tenant
        {
            Id = tenantId,
            Code = "t",
            Name = "T",
            Settings = new TenantSettings { TenantId = tenantId, Require2FA = false },
        };
        tenantRepo
            .GetByIdAsync(tenantId, Arg.Any<string[]>(), Arg.Any<CancellationToken>())
            .Returns(tenant);
        var hasher = Substitute.For<IPasswordHasher>();
        hasher.Verify("Pass!123", "pw-hash").Returns(true);
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(adminId);
        currentUser.IsAuthenticated.Returns(true);
        currentUser.IsAdmin.Returns(true);
        currentUser.GetClaim("jti").Returns("sid-upgrade-1");
        var audit = Substitute.For<IAuditService>();

        var sudo = new SudoService(
            cache,
            adminRepo,
            passkeyRepo,
            Substitute.For<IWebAuthnChallengeRepository>(),
            tenantRepo,
            hasher,
            Substitute.For<ITfaService>(),
            Substitute.For<IWebAuthnService>(),
            Substitute.For<IIdentityUnitOfWork>(),
            currentUser,
            audit,
            Microsoft.Extensions.Options.Options.Create(
                new JwtOptions { Secret = "sudo-unit-test-signing-key-32-chars!" }
            ),
            NullLogger<SudoService>.Instance,
            new HttpContextAccessor
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("jti", "sid-upgrade-1")], "Test")),
                },
            }
        );

        var pwTicket = await sudo.VerifyAndIssueAsync(
            adminId,
            new VerifySudoRequest("password", Password: "Pass!123")
        );
        pwTicket.IsSuccess.Should().BeTrue();

        // Upgrade policy via Passkey enrollment after password ticket was issued
        passkeys.Add(new AdminPasskey { Id = Guid.NewGuid(), AdminId = adminId, CredentialId = "c1", PublicKey = "p1" });

        var afterPasskey = await sudo.ValidateCurrentSessionElevationAsync(
            adminId,
            pwTicket.Value.SudoToken
        );
        afterPasskey.IsValid.Should().BeFalse();
        afterPasskey.FailureCode.Should().Be("Identity.SudoPolicyDowngradeRefused");

        // Second check after cache eviction must stay rejected
        var afterEviction = await sudo.ValidateCurrentSessionElevationAsync(
            adminId,
            pwTicket.Value.SudoToken
        );
        afterEviction.IsValid.Should().BeFalse();
        afterEviction.FailureCode.Should().Be("Identity.SudoRevokedOrExpired");
    }
}

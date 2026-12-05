using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Infrastructure.Features;
using Identity.Application.Options;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Identity.Infrastructure.Settings;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Identity.Application.Tests.Auth;

/// <summary>
/// Unit tests for <see cref="SecurityPolicyService"/> covering recursive <see cref="TenantSettings"/>
/// inheritance (max depth 10 + cycle guard), entitlement floor/ceiling/OR reconciliation,
/// <see cref="NoOpFeatureChecker"/> exclusion, and platform option fallbacks.
/// </summary>
public sealed class SecurityPolicyServiceTests
{
    private static SecurityPolicyService CreateSut(
        ITenantRepository tenantRepo,
        IFeatureChecker featureChecker,
        SecurityOptions? security = null,
        JwtOptions? jwt = null,
        VerificationSettings? verification = null
    ) =>
        new(
            tenantRepo,
            featureChecker,
            Microsoft.Extensions.Options.Options.Create(security ?? new SecurityOptions()),
            Microsoft.Extensions.Options.Options.Create(jwt ?? new JwtOptions()),
            Microsoft.Extensions.Options.Options.Create(verification ?? new VerificationSettings()),
            NullLogger<SecurityPolicyService>.Instance
        );

    private static Tenant MakeTenant(
        Guid id,
        Guid? parentId = null,
        TenantSettings? settings = null
    ) =>
        new()
        {
            Id = id,
            Name = $"Tenant-{id:N}",
            Code = $"t-{id.ToString("N")[..6]}",
            ParentTenantId = parentId,
            Settings = settings,
        };

    [Fact]
    public async Task GetEffectivePolicyAsync_ShouldReturnSystemFallbacks_WhenTenantIdIsNull()
    {
        var tenantRepo = Substitute.For<ITenantRepository>();
        var sut = CreateSut(
            tenantRepo,
            new NoOpFeatureChecker(),
            security: new SecurityOptions { MaxFailedAttempts = 7, LockoutMinutes = 25 },
            jwt: new JwtOptions { ExpiryMinutes = 20, RefreshExpiryDays = 14 },
            verification: new VerificationSettings
            {
                ExpirationMinutes = 12,
                PasswordResetExpirationMinutes = 18,
                MaxResendAttempts = 4,
                ResendCooldownMinutes = 45,
                MaxVerificationAttempts = 6,
                ResendWindowMinutes = 90,
            }
        );

        var policy = await sut.GetEffectivePolicyAsync(null, CancellationToken.None);

        policy.TenantId.Should().BeNull();
        policy.Password.MinLength.Should().Be(8);
        policy.Password.MaxLength.Should().Be(128);
        policy.Password.RequireUppercase.Should().BeTrue();
        policy.Password.RequireLowercase.Should().BeFalse();
        policy.Password.RequireDigit.Should().BeTrue();
        policy.Password.RequireSpecial.Should().BeFalse();
        policy.Password.ExpiryDays.Should().BeNull();
        policy.Password.HistoryCount.Should().Be(5);
        policy.Password.CheckBreachedPasswords.Should().BeTrue();
        policy.Lockout.MaxAttempts.Should().Be(7);
        policy.Lockout.LockoutMinutes.Should().Be(25);
        policy.Mfa.Require2FA.Should().BeFalse();
        policy.Session.AccessTokenExpiryMinutes.Should().Be(20);
        policy.Session.RefreshTokenExpiryDays.Should().Be(14);
        policy.Session.SessionTimeoutMinutes.Should().Be(60);
        policy.Session.MaxConcurrentSessions.Should().BeNull();
        policy.Verification.OtpExpirationMinutes.Should().Be(12);
        policy.Verification.PasswordResetExpirationMinutes.Should().Be(18);
        policy.Verification.MaxResendAttempts.Should().Be(4);
        policy.Verification.ResendCooldownMinutes.Should().Be(45);
        policy.Verification.MaxVerificationAttempts.Should().Be(6);
        policy.Verification.ResendWindowMinutes.Should().Be(90);
        await tenantRepo
            .DidNotReceiveWithAnyArgs()
            .GetByIdWithSettingsReadOnlyAsync(default, default);
    }

    [Fact]
    public async Task GetEffectivePolicyAsync_ShouldWalkRecursiveHierarchyWithinDepthLimitAndRejectDeeperChains()
    {
        var tenantRepo = Substitute.For<ITenantRepository>();
        var ids = Enumerable.Range(0, 11).Select(_ => Guid.NewGuid()).ToArray();
        var rootSettings = new TenantSettings
        {
            TenantId = ids[9],
            PasswordMinLength = 14,
            PasswordRequireLowercase = true,
            PasswordRequireSpecial = true,
            PasswordExpiryDays = 45,
            PasswordHistoryCount = 12,
            CheckBreachedPasswords = false,
            LoginLockoutThreshold = 4,
            LoginLockoutMinutes = 20,
            Require2FA = true,
        };

        for (var i = 0; i < 9; i++)
        {
            var tenant = MakeTenant(ids[i], ids[i + 1], settings: null);
            tenantRepo
                .GetByIdWithSettingsReadOnlyAsync(ids[i], Arg.Any<CancellationToken>())
                .Returns(tenant);
        }

        tenantRepo
            .GetByIdWithSettingsReadOnlyAsync(ids[9], Arg.Any<CancellationToken>())
            .Returns(MakeTenant(ids[9], ids[10], settings: rootSettings));

        tenantRepo
            .GetByIdWithSettingsReadOnlyAsync(ids[10], Arg.Any<CancellationToken>())
            .Returns(
                MakeTenant(
                    ids[10],
                    null,
                    settings: new TenantSettings { TenantId = ids[10], PasswordMinLength = 20 }
                )
            );

        var sut = CreateSut(tenantRepo, new NoOpFeatureChecker());

        // Depth index 9 is the 10th node visited (within MaxInheritanceDepth = 10)
        var inherited = await sut.GetEffectivePolicyAsync(ids[0], CancellationToken.None);
        inherited.Password.MinLength.Should().Be(14);
        inherited.Password.RequireLowercase.Should().BeTrue();
        inherited.Password.RequireSpecial.Should().BeTrue();
        inherited.Password.ExpiryDays.Should().Be(45);
        inherited.Password.HistoryCount.Should().Be(12);
        inherited.Password.CheckBreachedPasswords.Should().BeFalse();
        inherited.Lockout.MaxAttempts.Should().Be(4);
        inherited.Lockout.LockoutMinutes.Should().Be(20);
        inherited.Mfa.Require2FA.Should().BeTrue();

        // Depth index 10 exceeds MaxInheritanceDepth = 10 when rootSettings is removed -> falls back to system defaults
        var node0WithTooDeep = Guid.NewGuid();
        var chainRepo = Substitute.For<ITenantRepository>();
        var deepIds = Enumerable.Range(0, 11).Select(_ => Guid.NewGuid()).ToArray();
        deepIds[0] = node0WithTooDeep;
        for (var i = 0; i < 10; i++)
        {
            var node = MakeTenant(deepIds[i], deepIds[i + 1], settings: null);
            chainRepo
                .GetByIdWithSettingsReadOnlyAsync(deepIds[i], Arg.Any<CancellationToken>())
                .Returns(node);
        }

        chainRepo
            .GetByIdWithSettingsReadOnlyAsync(deepIds[10], Arg.Any<CancellationToken>())
            .Returns(
                MakeTenant(
                    deepIds[10],
                    null,
                    settings: new TenantSettings { TenantId = deepIds[10], PasswordMinLength = 19 }
                )
            );

        var deepSut = CreateSut(chainRepo, new NoOpFeatureChecker());
        var tooDeepSettings = await deepSut.GetEffectiveTenantSettingsAsync(
            node0WithTooDeep,
            CancellationToken.None
        );
        tooDeepSettings.Should().BeNull();

        var deepFallback = await deepSut.GetEffectivePolicyAsync(
            node0WithTooDeep,
            CancellationToken.None
        );
        deepFallback.Password.MinLength.Should().Be(8);
    }

    [Fact]
    public async Task GetEffectivePolicyAsync_ShouldGuardAgainstParentCycles()
    {
        var tenantRepo = Substitute.For<ITenantRepository>();
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();

        tenantRepo
            .GetByIdWithSettingsReadOnlyAsync(tenantA, Arg.Any<CancellationToken>())
            .Returns(MakeTenant(tenantA, tenantB, settings: null));
        tenantRepo
            .GetByIdWithSettingsReadOnlyAsync(tenantB, Arg.Any<CancellationToken>())
            .Returns(MakeTenant(tenantB, tenantA, settings: null));

        var sut = CreateSut(tenantRepo, new NoOpFeatureChecker());

        var settings = await sut.GetEffectiveTenantSettingsAsync(tenantA, CancellationToken.None);
        var policy = await sut.GetEffectivePolicyAsync(tenantA, CancellationToken.None);

        settings.Should().BeNull();
        policy.Password.MinLength.Should().Be(8);
        policy.Mfa.Require2FA.Should().BeFalse();
    }

    [Fact]
    public async Task GetEffectivePolicyAsync_ShouldReconcileEntitlementFloorsCeilingsClampsAndNoOpExclusion()
    {
        var tenantId = Guid.NewGuid();
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .GetByIdWithSettingsReadOnlyAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                MakeTenant(
                    tenantId,
                    settings: new TenantSettings
                    {
                        TenantId = tenantId,
                        PasswordMinLength = 10,
                        PasswordHistoryCount = 40, // clamped to 24
                        LoginLockoutThreshold = 8,
                        LoginLockoutMinutes = 15,
                        Require2FA = false,
                    }
                )
            );

        // NoOpFeatureChecker must NEVER flip Require2FA to true or clamp limits with -1
        var noOpSut = CreateSut(tenantRepo, new NoOpFeatureChecker());
        var noOpPolicy = await noOpSut.GetEffectivePolicyAsync(tenantId, CancellationToken.None);
        noOpPolicy.Mfa.Require2FA.Should().BeFalse();
        noOpPolicy.Password.MinLength.Should().Be(10);
        noOpPolicy.Password.HistoryCount.Should().Be(24);
        noOpPolicy.Lockout.MaxAttempts.Should().Be(8);
        noOpPolicy.Session.SessionTimeoutMinutes.Should().Be(60);
        noOpPolicy.Session.MaxConcurrentSessions.Should().BeNull();

        // Real entitlement limits tighten relaxed tenant values (floor for MinLength, ceiling for MaxAttempts, OR for Require2FA)
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .GetLimitAsync(
                tenantId,
                "Identity.PasswordPolicy.MinLength",
                Arg.Any<CancellationToken>()
            )
            .Returns(14);
        featureChecker
            .GetLimitAsync(tenantId, "Identity.Login.MaxAttempts", Arg.Any<CancellationToken>())
            .Returns(4);
        featureChecker
            .IsEnabledAsync(tenantId, "Identity.Require2FA", Arg.Any<CancellationToken>())
            .Returns(true);
        featureChecker
            .GetLimitAsync(
                tenantId,
                "Identity.Session.TimeoutMinutes",
                Arg.Any<CancellationToken>()
            )
            .Returns(30);
        featureChecker
            .GetLimitAsync(tenantId, "Identity.Session.MaxConcurrent", Arg.Any<CancellationToken>())
            .Returns(3);

        var strictSut = CreateSut(tenantRepo, featureChecker);
        var reconciled = await strictSut.GetEffectivePolicyAsync(tenantId, CancellationToken.None);
        reconciled.Password.MinLength.Should().Be(14);
        reconciled.Lockout.MaxAttempts.Should().Be(4);
        reconciled.Mfa.Require2FA.Should().BeTrue();
        reconciled.Session.SessionTimeoutMinutes.Should().Be(30);
        reconciled.Session.MaxConcurrentSessions.Should().Be(3);

        // Stricter tenant settings still beat softer entitlement limits
        var stricterTenantId = Guid.NewGuid();
        tenantRepo
            .GetByIdWithSettingsReadOnlyAsync(stricterTenantId, Arg.Any<CancellationToken>())
            .Returns(
                MakeTenant(
                    stricterTenantId,
                    settings: new TenantSettings
                    {
                        TenantId = stricterTenantId,
                        PasswordMinLength = 200, // clamped to 128
                        PasswordHistoryCount = -2, // clamped to 0
                        LoginLockoutThreshold = 2,
                        Require2FA = false,
                    }
                )
            );
        featureChecker
            .GetLimitAsync(
                stricterTenantId,
                "Identity.PasswordPolicy.MinLength",
                Arg.Any<CancellationToken>()
            )
            .Returns(10);
        featureChecker
            .GetLimitAsync(
                stricterTenantId,
                "Identity.Login.MaxAttempts",
                Arg.Any<CancellationToken>()
            )
            .Returns(6);
        featureChecker
            .IsEnabledAsync(stricterTenantId, "Identity.Require2FA", Arg.Any<CancellationToken>())
            .Returns(false);

        var tenantWins = await strictSut.GetPasswordPolicyAsync(
            stricterTenantId,
            CancellationToken.None
        );
        var tenantEffective = await strictSut.GetEffectivePolicyAsync(
            stricterTenantId,
            CancellationToken.None
        );
        tenantWins.MinLength.Should().Be(128);
        tenantWins.HistoryCount.Should().Be(0);
        tenantEffective.Lockout.MaxAttempts.Should().Be(2);
    }
}

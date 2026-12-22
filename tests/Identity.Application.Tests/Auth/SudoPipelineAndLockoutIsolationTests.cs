using System.Security.Claims;
using System.Text;
using System.Text.Json;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Behaviors;
using Identity.Application.Commands.Passkey;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests.Auth;

/// <summary>
/// Regression tests for SUDO-03 (dead attribute removal &amp; cross-module Sudo pipeline
/// enforcement) and SUDO-04 (platform vs tenant lockout isolation in biometric Sudo).
/// </summary>
public sealed class SudoPipelineAndLockoutIsolationTests
{
    [Fact]
    public void RequireSudoVerificationAttribute_ShouldBeRemoved_FromIdentityApplication()
    {
        var removedAttr = typeof(ISovereignSudoProtectedCommand).Assembly.GetType(
            "Identity.Application.Behaviors.RequireSudoVerificationAttribute"
        );
        removedAttr.Should().BeNull();
    }

    [Fact]
    public async Task SovereignAccountSecurityBehavior_ShouldEnforceSudoAndAuth_ForExternalNamespaceCommand()
    {
        var adminId = Guid.NewGuid();
        var currentUser = Substitute.For<ICurrentUser>();
        var evaluator = Substitute.For<ISovereignAccountSecurityEvaluator>();
        var sudoService = Substitute.For<ISudoService>();
        evaluator
            .EvaluateIpAllowlistAsync(
                Arg.Any<Guid>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((true, null));

        var behavior = new SovereignAccountSecurityBehavior<
            ExternalModule.Billing.Commands.RotateMerchantWebhookSecretCommand,
            Result
        >(currentUser, evaluator, sudoService);

        currentUser.Id.Returns((Guid?)null);
        var nextCalled = false;
        var unauthResult = await behavior.Handle(
            new ExternalModule.Billing.Commands.RotateMerchantWebhookSecretCommand(),
            () =>
            {
                nextCalled = true;
                return Task.FromResult(Result.Success());
            },
            CancellationToken.None
        );
        unauthResult.IsFailure.Should().BeTrue();
        unauthResult.Error.Type.Should().Be(ErrorType.Unauthorized);
        unauthResult.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
        nextCalled.Should().BeFalse();

        currentUser.Id.Returns(adminId);
        currentUser.IpAddress.Returns("127.0.0.1");
        sudoService
            .ValidateCurrentSessionElevationAsync(
                adminId,
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new SudoValidationOutcome(
                    false,
                    "Identity.SudoRequired",
                    "Sudo required",
                    null,
                    null
                )
            );

        var blockedResult = await behavior.Handle(
            new ExternalModule.Billing.Commands.RotateMerchantWebhookSecretCommand(),
            () =>
            {
                nextCalled = true;
                return Task.FromResult(Result.Success());
            },
            CancellationToken.None
        );
        blockedResult.IsFailure.Should().BeTrue();
        blockedResult.Error.Type.Should().Be(ErrorType.Forbidden);
        blockedResult.Error.Code.Should().Be("Identity.SudoRequired");
        nextCalled.Should().BeFalse();

        sudoService
            .ValidateCurrentSessionElevationAsync(
                adminId,
                "valid-sudo-jwt",
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new SudoValidationOutcome(
                    true,
                    null,
                    null,
                    "passkey",
                    DateTime.UtcNow.AddMinutes(10)
                )
            );

        var allowedResult = await behavior.Handle(
            new ExternalModule.Billing.Commands.RotateMerchantWebhookSecretCommand(
                "valid-sudo-jwt"
            ),
            () =>
            {
                nextCalled = true;
                return Task.FromResult(Result.Success());
            },
            CancellationToken.None
        );
        allowedResult.IsSuccess.Should().BeTrue();
        nextCalled.Should().BeTrue();
    }

    [Fact]
    public async Task BiometricSudoVerify_ForPlatformAdminWithTenantContext_ShouldUsePlatformLockoutPolicy()
    {
        var adminId = Guid.NewGuid();
        var drillDownTenantId = Guid.NewGuid();
        var platformAdmin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            TenantId = null,
            Username = "platform.root",
            Email = "root@scripe.test",
            IsSuperAdmin = true,
            IsActive = true,
            IsAccountActivated = true,
        };

        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo
            .GetByIdTrackedIgnoreFiltersAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(platformAdmin);
        adminRepo.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(platformAdmin);

        var passkeyRepo = Substitute.For<IAdminPasskeyRepository>();
        var challengeRepo = Substitute.For<IWebAuthnChallengeRepository>();
        var policySvc = Substitute.For<ISecurityPolicyService>();
        policySvc
            .GetEffectivePolicyAsync(null, Arg.Any<CancellationToken>())
            .Returns(CreatePolicy(null, 2, 30));
        policySvc
            .GetEffectivePolicyAsync(drillDownTenantId, Arg.Any<CancellationToken>())
            .Returns(CreatePolicy(drillDownTenantId, 10, 5));

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(adminId);
        currentUser.IsAdmin.Returns(true);
        currentUser.IsAuthenticated.Returns(true);
        currentUser.IsImpersonating.Returns(false);
        currentUser.TenantId.Returns(drillDownTenantId);
        currentUser.GetClaim("jti").Returns("sid-platform-drilldown");

        var accessor = new HttpContextAccessor
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(
                    new ClaimsIdentity([new Claim("jti", "sid-platform-drilldown")], "Test")
                ),
            },
        };

        var sudoService = new SudoService(
            new MemoryDistributedCache(
                Microsoft.Extensions.Options.Options.Create(new MemoryDistributedCacheOptions())
            ),
            adminRepo,
            passkeyRepo,
            challengeRepo,
            Substitute.For<ITenantRepository>(),
            Substitute.For<IPasswordHasher>(),
            Substitute.For<ITfaService>(),
            Substitute.For<IWebAuthnService>(),
            Substitute.For<IIdentityUnitOfWork>(),
            currentUser,
            Substitute.For<IAuditService>(),
            Microsoft.Extensions.Options.Options.Create(
                new JwtOptions { Secret = "sudo-unit-test-signing-key-32-chars!" }
            ),
            NullLogger<SudoService>.Instance,
            accessor,
            null,
            policySvc
        );

        var b64UrlChallenge = WebAuthnChallengeHelper.ToBase64Url(new byte[32]);
        var clientDataJson = WebAuthnChallengeHelper.ToBase64Url(
            Encoding.UTF8.GetBytes(
                JsonSerializer.Serialize(
                    new
                    {
                        type = "webauthn.get",
                        challenge = b64UrlChallenge,
                        origin = "https://admin.scripe.org",
                    }
                )
            )
        );
        challengeRepo
            .ConsumeAtomicallyAsync(
                Arg.Any<string>(),
                "sudo",
                adminId,
                Arg.Any<string?>(),
                "tok-1",
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new WebAuthnChallenge
                {
                    Id = Guid.NewGuid(),
                    AdminId = adminId,
                    CeremonyType = "sudo",
                    Challenge = b64UrlChallenge,
                    ChallengeToken = "tok-1",
                    Origin = "https://admin.scripe.org",
                    OptionsJson = "{\"challenge\":\"abc\"}",
                    ExpiresAt = DateTime.UtcNow.AddMinutes(5),
                }
            );

        var handler = new BiometricSudoVerifyHandler(
            currentUser,
            passkeyRepo,
            challengeRepo,
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IWebAuthnService>(),
            sudoService,
            Substitute.For<IAuditService>(),
            NullLogger<BiometricSudoVerifyHandler>.Instance
        );
        var cmd = new BiometricSudoVerifyCommand(
            "dW5rbm93bg",
            "AAAA",
            clientDataJson,
            "AAAA",
            ChallengeToken: "tok-1"
        );

        var attempt1 = await handler.Handle(cmd, CancellationToken.None);
        attempt1.IsFailure.Should().BeTrue();
        attempt1.Error.Code.Should().Be("Identity.SudoVerificationFailed");

        var attempt2 = await handler.Handle(cmd, CancellationToken.None);
        attempt2.IsFailure.Should().BeTrue();
        attempt2.Error.Code.Should().Be("Identity.SudoBruteForceLocked");

        await policySvc.Received(2).GetEffectivePolicyAsync(null, Arg.Any<CancellationToken>());
        await policySvc
            .DidNotReceive()
            .GetEffectivePolicyAsync(drillDownTenantId, Arg.Any<CancellationToken>());
    }

    private static EffectiveSecurityPolicyDto CreatePolicy(
        Guid? tenantId,
        int maxAttempts,
        int lockoutMinutes
    ) =>
        new(
            tenantId,
            new PasswordPolicyDto(8, 128, false, false, false, false, null, 0, false),
            new LockoutPolicyDto(MaxAttempts: maxAttempts, LockoutMinutes: lockoutMinutes),
            new MfaPolicyDto(false),
            new SessionPolicyDto(60, 7, 60, null),
            new VerificationPolicyDto(15, 15, 3, 15, 5, 60)
        );
}

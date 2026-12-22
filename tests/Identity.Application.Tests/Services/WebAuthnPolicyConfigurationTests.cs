using System.Security.Claims;
using System.Text.Json;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Passkey;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests.Services;

/// <summary>
/// Regression tests verifying PK-04 security hardening: strict default user verification,
/// configurable challenge TTL propagation across passkey and Sudo ceremonies, and fail-closed
/// origin policy enforcement outside Development/Testing environments.
/// </summary>
public sealed class WebAuthnPolicyConfigurationTests
{
    [Fact]
    public void WebAuthnOptions_ShouldDefaultToRequiredUserVerification_And300sChallengeTtl()
    {
        var defaults = new WebAuthnOptions();

        defaults.UserVerification.Should().Be("required");
        defaults.ChallengeTtlSeconds.Should().Be(300);
    }

    [Fact]
    public async Task BeginRegistrationWithMode_WhenUserVerificationUnset_ShouldRequireUserVerification()
    {
        var service = CreateService(
            environmentName: Environments.Production,
            options: new WebAuthnOptions
            {
                RpId = "admin.scripe.org",
                AllowedRpIds = ["admin.scripe.org"],
                Origin = "https://admin.scripe.org",
                AllowedOrigins = ["https://admin.scripe.org"],
                UserVerification = string.Empty,
            }
        );

        var result = await service.BeginRegistrationWithModeAsync(
            Guid.NewGuid(),
            "root.admin",
            "Root Admin",
            Array.Empty<byte[]>(),
            mode: "hybrid",
            origin: "https://admin.scripe.org"
        );

        result.Options.AuthenticatorSelection.UserVerification.Should().Be("required");
        using var doc = JsonDocument.Parse(result.OptionsJson);
        doc.RootElement.GetProperty("authenticatorSelection")
            .GetProperty("userVerification")
            .GetString()
            .Should()
            .Be("required");
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    [InlineData(null)]
    public async Task OriginPolicy_OutsideDevelopmentOrTesting_ShouldFailClosedWhenNoValidOriginsConfigured(
        string? environmentName
    )
    {
        var service = CreateService(
            environmentName: environmentName,
            options: new WebAuthnOptions
            {
                RpId = "admin.scripe.org",
                AllowedRpIds = ["admin.scripe.org"],
                Origin = string.Empty,
                AllowedOrigins = [],
                Origins = [],
            }
        );

        var regAct = () =>
            service.BeginRegistrationWithModeAsync(
                Guid.NewGuid(),
                "admin",
                "Admin",
                Array.Empty<byte[]>(),
                origin: "https://localhost:3000"
            );
        var authAct = () =>
            service.BeginAuthenticationWithOptionsAsync(
                allowedCredentials: null,
                origin: "https://localhost:3000"
            );

        await Assert.ThrowsAsync<InvalidOperationException>(regAct);
        await Assert.ThrowsAsync<InvalidOperationException>(authAct);
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Testing")]
    public async Task OriginPolicy_InDevelopmentOrTesting_ShouldAllowLocalhostFallbackWhenUnconfigured(
        string environmentName
    )
    {
        var service = CreateService(
            environmentName: environmentName,
            options: new WebAuthnOptions
            {
                RpId = "localhost",
                AllowedRpIds = ["localhost"],
                Origin = string.Empty,
                AllowedOrigins = [],
                Origins = [],
            }
        );

        var result = await service.BeginAuthenticationWithOptionsAsync(
            allowedCredentials: null,
            origin: "https://localhost:3000"
        );

        result.ResolvedOrigin.Should().Be("https://localhost:3000");
    }

    [Fact]
    public async Task ConfiguredChallengeTtlSeconds_ShouldControlPasskeyAndSudoChallengeExpiry()
    {
        const int customTtlSeconds = 120;
        var opts = new WebAuthnOptions
        {
            RpId = "admin.scripe.org",
            AllowedRpIds = ["admin.scripe.org"],
            Origin = "https://admin.scripe.org",
            AllowedOrigins = ["https://admin.scripe.org"],
            ChallengeTtlSeconds = customTtlSeconds,
            UserVerification = "required",
        };
        var webAuthnService = CreateService(Environments.Production, opts);

        var adminId = Guid.NewGuid();
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            Username = "passkey.ttl.admin",
            Email = "ttl@scripe.test",
            IsActive = true,
            IsAccountActivated = true,
        };

        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo
            .GetByIdTrackedIgnoreFiltersAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(admin);
        adminRepo.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);

        var passkeyRepo = Substitute.For<IAdminPasskeyRepository>();
        passkeyRepo
            .GetByAdminIdAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(
                new List<UserPasskey>
                {
                    new()
                    {
                        Id = Guid.NewGuid(),
                        AdminId = adminId,
                        CredentialId = "AQIDBA",
                        PublicKey = "AQIDBA",
                        DeviceName = "Key 1",
                    },
                }
            );

        var capturedChallenges = new List<WebAuthnChallenge>();
        var challengeRepo = Substitute.For<IWebAuthnChallengeRepository>();
        challengeRepo
            .AddAsync(
                Arg.Do<WebAuthnChallenge>(c => capturedChallenges.Add(c)),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci => ci.Arg<WebAuthnChallenge>());

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(adminId);
        currentUser.IsAdmin.Returns(true);
        currentUser.IsImpersonating.Returns(false);

        var regHandler = new BeginPasskeyRegistrationHandler(
            currentUser,
            adminRepo,
            passkeyRepo,
            challengeRepo,
            Substitute.For<IIdentityUnitOfWork>(),
            webAuthnService,
            NullLogger<BeginPasskeyRegistrationHandler>.Instance
        );
        var regResult = await regHandler.Handle(
            new BeginPasskeyRegistrationCommand("Device", "hybrid"),
            CancellationToken.None
        );
        regResult.IsSuccess.Should().BeTrue();

        var authHandler = new BeginPasskeyAuthenticationHandler(
            adminRepo,
            passkeyRepo,
            challengeRepo,
            Substitute.For<IIdentityUnitOfWork>(),
            webAuthnService,
            NullLogger<BeginPasskeyAuthenticationHandler>.Instance
        );
        var authResult = await authHandler.Handle(
            new BeginPasskeyAuthenticationCommand(null, null),
            CancellationToken.None
        );
        authResult.IsSuccess.Should().BeTrue();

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
            webAuthnService,
            Substitute.For<IIdentityUnitOfWork>(),
            currentUser,
            Substitute.For<IAuditService>(),
            Microsoft.Extensions.Options.Options.Create(
                new JwtOptions { Secret = "sudo-unit-test-signing-key-32-chars!" }
            ),
            NullLogger<SudoService>.Instance,
            webAuthnOptions: Microsoft.Extensions.Options.Options.Create(opts)
        );
        var sudoResult = await sudoService.BeginPasskeyChallengeAsync(
            adminId,
            CancellationToken.None
        );
        sudoResult.IsSuccess.Should().BeTrue();

        capturedChallenges.Should().HaveCount(3);
        foreach (var ch in capturedChallenges)
        {
            var ttlRemaining = (ch.ExpiresAt - DateTime.UtcNow).TotalSeconds;
            ttlRemaining.Should().BeInRange(customTtlSeconds - 15, customTtlSeconds + 5);
        }
    }

    private static Fido2PasskeyService CreateService(
        string? environmentName,
        WebAuthnOptions options
    )
    {
        var accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns(new DefaultHttpContext());

        IHostEnvironment? hostEnv = null;
        if (environmentName is not null)
        {
            hostEnv = Substitute.For<IHostEnvironment>();
            hostEnv.EnvironmentName.Returns(environmentName);
        }

        return new Fido2PasskeyService(
            new ConfigurationBuilder().Build(),
            accessor,
            NullLogger<Fido2PasskeyService>.Instance,
            Microsoft.Extensions.Options.Options.Create(options),
            hostEnv
        );
    }
}

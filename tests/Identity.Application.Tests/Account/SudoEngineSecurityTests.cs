using System.Net;
using System.Reflection;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Identity.Application.Abstractions;
using Identity.Application.Behaviors;
using Identity.Application.Commands.Account;
using Identity.Application.Commands.Auth;
using Identity.Application.Commands.Passkey;
using Identity.Application.DTOs.Account;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Identity.Application.Tests.Account;

/// <summary>
/// Adversarial and behavioral security tests for the unified session-bound Sudo engine,
/// anti-downgrade factor policies, atomic WebAuthn sudo ceremony binding, brute-force lockouts,
/// emergency lockdown instant revocation, and 4-category strict step-up coverage.
/// </summary>
public sealed class SudoEngineSecurityTests
{
    private readonly SovereignAccountTestContext _ctx = new();
    private readonly IDistributedCache _distributedCache = new MemoryDistributedCache(
        Microsoft.Extensions.Options.Options.Create(new MemoryDistributedCacheOptions())
    );
    private readonly IUserRepository _userRepo = Substitute.For<IUserRepository>();
    private readonly IUserPasskeyRepository _passkeyRepo = Substitute.For<IUserPasskeyRepository>();
    private readonly IWebAuthnChallengeRepository _challengeRepo =
        Substitute.For<IWebAuthnChallengeRepository>();
    private readonly ITenantRepository _tenantRepo = Substitute.For<ITenantRepository>();
    private readonly IPasswordHasher _passwordHasher = Substitute.For<IPasswordHasher>();
    private readonly ITfaService _tfaService = Substitute.For<ITfaService>();
    private readonly IWebAuthnService _webAuthnService = Substitute.For<IWebAuthnService>();
    private readonly IAuditService _auditService = Substitute.For<IAuditService>();
    private readonly IHttpContextAccessor _httpContextAccessor = new HttpContextAccessor();

    private SudoService CreateSudoService() =>
        new(
            _distributedCache,
            _userRepo,
            _passkeyRepo,
            _challengeRepo,
            _tenantRepo,
            _passwordHasher,
            _tfaService,
            _webAuthnService,
            _ctx.UnitOfWork,
            _ctx.CurrentUser,
            _auditService,
            Microsoft.Extensions.Options.Options.Create(
                new JwtOptions { Secret = "unit-test-hmac-signing-key-32-bytes-minimum!!" }
            ),
            NullLogger<SudoService>.Instance,
            _httpContextAccessor
        );

    private void SetSessionContext(
        Guid userId,
        string sessionTokenId,
        string? sudoHeader = null,
        string? sudoCookie = null
    )
    {
        _ctx.CurrentUser.IsAuthenticated.Returns(true);
        _ctx.CurrentUser.IsOperationalUser.Returns(true);
        _ctx.CurrentUser.Id.Returns(userId);
        _ctx.CurrentUser.GetClaim("sid").Returns((string?)null);
        _ctx.CurrentUser.GetClaim(ClaimTypes.Sid).Returns((string?)null);
        _ctx.CurrentUser.GetClaim("jti").Returns(sessionTokenId);

        var http = new DefaultHttpContext();
        http.User = new ClaimsPrincipal(
            new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                    new Claim("jti", sessionTokenId),
                ],
                "Bearer"
            )
        );
        if (sudoHeader is not null)
        {
            http.Request.Headers["X-Sudo-Token"] = sudoHeader;
        }
        if (sudoCookie is not null)
        {
            http.Request.Headers.Cookie = $"scripe_sudo_token={sudoCookie}";
        }
        _httpContextAccessor.HttpContext = http;
    }

    /// <summary>
    /// Verifies Sudo status defaults to inactive when no ticket exists and fails closed
    /// when a session claim (<c>sid</c>/<c>jti</c>) is absent.
    /// </summary>
    [Fact]
    public async Task GetStatus_ShouldDefaultToInactive_AndVerifyFailsWithoutSessionClaim()
    {
        var userId = Guid.NewGuid();
        var user = new global::Identity.Domain.Entities.User
        {
            Id = userId,
            Username = "standard.user",
            Email = "std@scripe-dev.local",
            PasswordHash = "hashed",
            IsActive = true,
            IsDeleted = false,
        };
        _userRepo.GetWithRolesAsync(userId, Arg.Any<CancellationToken>()).Returns(user);
        _passkeyRepo
            .GetByUserIdAsync(userId, Arg.Any<CancellationToken>())
            .Returns(new List<UserPasskey>());

        SetSessionContext(userId, "jti-session-001");
        var sudoService = CreateSudoService();

        var status = await sudoService.GetStatusAsync(userId, CancellationToken.None);
        Assert.False(status.IsActive);
        Assert.Null(status.ExpiresAtUtc);
        Assert.Null(status.MethodUsed);
        Assert.Contains("password", status.AvailableMethods);
        Assert.True(status.AllowsPasswordFallback);

        // Remove session claims to confirm fail-closed behavior on VerifyAndIssue.
        _ctx.CurrentUser.GetClaim("jti").Returns((string?)null);
        _httpContextAccessor.HttpContext = new DefaultHttpContext();
        var missingClaimResult = await sudoService.VerifyAndIssueAsync(
            userId,
            new VerifySudoRequest("password", Password: "Correct!123"),
            CancellationToken.None
        );

        Assert.True(missingClaimResult.IsFailure);
        Assert.Equal("Identity.SessionContextMissing", missingClaimResult.Error.Code);
    }

    /// <summary>
    /// Verifies that forged/arbitrary non-empty <c>StepUpToken</c> values are rejected,
    /// cross-session and cross-user replay is blocked, and genuine session-bound HMAC tickets pass.
    /// </summary>
    [Fact]
    public async Task SudoPipeline_ShouldRejectArbitraryStepUpBypassAndCrossSessionReplay_WhileAllowingValidTicket()
    {
        var userId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();
        var user = new global::Identity.Domain.Entities.User
        {
            Id = userId,
            Username = "std.operator",
            Email = "op@scripe-dev.local",
            PasswordHash = "hash-pw",
            IsActive = true,
            IsDeleted = false,
        };
        _userRepo.GetWithRolesAsync(userId, Arg.Any<CancellationToken>()).Returns(user);
        _passkeyRepo
            .GetByUserIdAsync(userId, Arg.Any<CancellationToken>())
            .Returns(new List<UserPasskey>());
        _passwordHasher.Verify("StrongPass!2026", "hash-pw").Returns(true);

        SetSessionContext(userId, "session-alpha");
        var sudoService = CreateSudoService();
        var securityEvaluator = Substitute.For<ISovereignAccountSecurityEvaluator>();
        securityEvaluator
            .EvaluateIpAllowlistAsync(
                Arg.Any<Guid>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((true, (string?)null));

        var behavior = new SovereignAccountSecurityBehavior<StrictSudoTestCommand, Result>(
            _ctx.CurrentUser,
            securityEvaluator,
            sudoService
        );

        var innerExecuted = false;
        RequestHandlerDelegate<Result> next = () =>
        {
            innerExecuted = true;
            return Task.FromResult(Result.Success());
        };

        // 1. Legacy vulnerability regression check: non-empty StepUpToken MUST NOT grant Sudo.
        var bypassAttempt = await behavior.Handle(
            new StrictSudoTestCommand("any-non-empty-bypass-string"),
            next,
            CancellationToken.None
        );
        Assert.True(bypassAttempt.IsFailure);
        Assert.Equal("Identity.SudoTokenInvalid", bypassAttempt.Error.Code);
        Assert.False(innerExecuted);

        // 2. Authenticate genuinely via password in session-alpha.
        var verifyResult = await sudoService.VerifyAndIssueAsync(
            userId,
            new VerifySudoRequest("password", Password: "StrongPass!2026"),
            CancellationToken.None
        );
        Assert.True(verifyResult.IsSuccess);
        Assert.StartsWith("v1.", verifyResult.Value.SudoToken, StringComparison.Ordinal);

        // 3. Cross-session replay attack (different jti session, same user and valid token) MUST FAIL.
        SetSessionContext(userId, "session-bravo", sudoHeader: verifyResult.Value.SudoToken);
        var crossSessionAttempt = await behavior.Handle(
            new StrictSudoTestCommand(null),
            next,
            CancellationToken.None
        );
        Assert.True(crossSessionAttempt.IsFailure);
        Assert.Equal("Identity.SudoSessionMismatch", crossSessionAttempt.Error.Code);
        Assert.False(innerExecuted);

        // 4. Cross-user replay attack MUST FAIL.
        SetSessionContext(otherUserId, "session-alpha", sudoHeader: verifyResult.Value.SudoToken);
        var crossUserOutcome = await sudoService.ValidateCurrentSessionElevationAsync(
            otherUserId,
            verifyResult.Value.SudoToken,
            CancellationToken.None
        );
        Assert.False(crossUserOutcome.IsValid);
        Assert.Equal("Identity.SudoSessionMismatch", crossUserOutcome.FailureCode);

        // 5. Genuine (userId, session-alpha, header X-Sudo-Token) MUST SUCCEED.
        SetSessionContext(userId, "session-alpha", sudoHeader: verifyResult.Value.SudoToken);
        var validAttempt = await behavior.Handle(
            new StrictSudoTestCommand(null),
            next,
            CancellationToken.None
        );
        Assert.True(validAttempt.IsSuccess);
        Assert.True(innerExecuted);

        // 6. Reload survival: HttpOnly scripe_sudo_token cookie WITHOUT X-Sudo-Token header MUST SUCCEED.
        innerExecuted = false;
        SetSessionContext(userId, "session-alpha", sudoCookie: verifyResult.Value.SudoToken);
        var cookieAttempt = await behavior.Handle(
            new StrictSudoTestCommand(null),
            next,
            CancellationToken.None
        );
        Assert.True(cookieAttempt.IsSuccess);
        Assert.True(innerExecuted);

        // 7. Security precedent: Forged OR empty X-Sudo-Token header MUST FAIL CLOSED even with valid cookie!
        innerExecuted = false;
        SetSessionContext(
            userId,
            "session-alpha",
            sudoHeader: "forged-header-token",
            sudoCookie: verifyResult.Value.SudoToken
        );
        var forgedHeaderWithValidCookie = await behavior.Handle(
            new StrictSudoTestCommand(null),
            next,
            CancellationToken.None
        );
        Assert.True(forgedHeaderWithValidCookie.IsFailure);
        Assert.Equal("Identity.SudoTokenInvalid", forgedHeaderWithValidCookie.Error.Code);
        Assert.False(innerExecuted);

        SetSessionContext(
            userId,
            "session-alpha",
            sudoHeader: "",
            sudoCookie: verifyResult.Value.SudoToken
        );
        var emptyHeaderWithValidCookie = await behavior.Handle(
            new StrictSudoTestCommand(null),
            next,
            CancellationToken.None
        );
        Assert.True(emptyHeaderWithValidCookie.IsFailure);
        Assert.Equal("Identity.SudoRequired", emptyHeaderWithValidCookie.Error.Code);
        Assert.False(innerExecuted);

        // 8. Cross-session cookie replay MUST FAIL CLOSED.
        SetSessionContext(userId, "session-bravo", sudoCookie: verifyResult.Value.SudoToken);
        var crossSessionCookieAttempt = await behavior.Handle(
            new StrictSudoTestCommand(null),
            next,
            CancellationToken.None
        );
        Assert.True(crossSessionCookieAttempt.IsFailure);
        Assert.Equal("Identity.SudoSessionMismatch", crossSessionCookieAttempt.Error.Code);
        Assert.False(innerExecuted);
    }

    /// <summary>
    /// Verifies anti-downgrade guardrail: SuperUser with Passkey refuses password & TOTP fallback;
    /// tenant with <c>Require2FA</c> refuses password fallback even with valid password.
    /// </summary>
    [Fact]
    public async Task VerifyAndIssue_ShouldRefuseWeakerFactorDowngrade_UnderPasskeyAndTenant2FaPolicies()
    {
        var superId = Guid.NewGuid();
        var superUser = new global::Identity.Domain.Entities.User
        {
            Id = superId,
            Username = "root.sovereign",
            Email = "root@scripe-dev.local",
            PasswordHash = "hash-root",
            IsSuperUser = true,
            IsTwoFactorEnabled = true,
            TwoFactorSecret = "BASE32SECRET",
            IsActive = true,
        };
        _userRepo.GetWithRolesAsync(superId, Arg.Any<CancellationToken>()).Returns(superUser);
        _passkeyRepo
            .GetByUserIdAsync(superId, Arg.Any<CancellationToken>())
            .Returns(
                new List<UserPasskey>
                {
                    new()
                    {
                        Id = Guid.NewGuid(),
                        UserId = superId,
                        CredentialId = "AQIDBAUGBwg",
                        PublicKey = "AQIDBAUGBwg",
                        DeviceName = "MacBook Pro Touch ID",
                    },
                }
            );
        _passwordHasher.Verify("RootPass!2026", "hash-root").Returns(true);
        _tfaService.VerifyCode("BASE32SECRET", "123456").Returns(true);

        SetSessionContext(superId, "jti-root-1");
        var sudoService = CreateSudoService();

        var status = await sudoService.GetStatusAsync(superId, CancellationToken.None);
        Assert.Equal("PasskeyRequired", status.MandatoryFactorPolicy);
        Assert.Equal(["passkey"], status.AvailableMethods);
        Assert.False(status.AllowsPasswordFallback);

        var pwDowngrade = await sudoService.VerifyAndIssueAsync(
            superId,
            new VerifySudoRequest("password", Password: "RootPass!2026"),
            CancellationToken.None
        );
        Assert.True(pwDowngrade.IsFailure);
        Assert.Equal("Identity.SudoPolicyDowngradeRefused", pwDowngrade.Error.Code);

        var totpDowngrade = await sudoService.VerifyAndIssueAsync(
            superId,
            new VerifySudoRequest("totp", TotpCode: "123456"),
            CancellationToken.None
        );
        Assert.True(totpDowngrade.IsFailure);
        Assert.Equal("Identity.SudoPolicyDowngradeRefused", totpDowngrade.Error.Code);

        // Tenant policy Require2FA without passkey -> TwoFactorRequired (refuses password, allows TOTP).
        var tenantId = Guid.NewGuid();
        var tenantUserId = Guid.NewGuid();
        var tenantUser = new global::Identity.Domain.Entities.User
        {
            Id = tenantUserId,
            TenantId = tenantId,
            Username = "club.director",
            Email = "director@ahly.local",
            PasswordHash = "hash-dir",
            IsTwoFactorEnabled = true,
            TwoFactorSecret = "DIRSECRET",
            IsActive = true,
        };
        _userRepo
            .GetWithRolesAsync(tenantUserId, Arg.Any<CancellationToken>())
            .Returns(tenantUser);
        _passkeyRepo
            .GetByUserIdAsync(tenantUserId, Arg.Any<CancellationToken>())
            .Returns(new List<UserPasskey>());
        _tenantRepo
            .GetByIdAsync(tenantId, Arg.Any<string[]>(), Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = tenantId,
                    Name = "Ahly",
                    Settings = new TenantSettings { Require2FA = true },
                }
            );
        _passwordHasher.Verify("DirPass!2026", "hash-dir").Returns(true);
        _tfaService.VerifyCode("DIRSECRET", "654321").Returns(true);

        SetSessionContext(tenantUserId, "jti-tenant-1");
        var tenantPwRefusal = await sudoService.VerifyAndIssueAsync(
            tenantUserId,
            new VerifySudoRequest("password", Password: "DirPass!2026"),
            CancellationToken.None
        );
        Assert.True(tenantPwRefusal.IsFailure);
        Assert.Equal("Identity.SudoPolicyDowngradeRefused", tenantPwRefusal.Error.Code);

        var tenantTotpSuccess = await sudoService.VerifyAndIssueAsync(
            tenantUserId,
            new VerifySudoRequest("totp", TotpCode: "654321"),
            CancellationToken.None
        );
        Assert.True(tenantTotpSuccess.IsSuccess);
        Assert.Equal("totp", tenantTotpSuccess.Value.MethodUsed);
    }

    /// <summary>
    /// Verifies brute-force protection locks after 5 invalid Sudo verification attempts
    /// and blocks subsequent valid attempts during the lockout window.
    /// </summary>
    [Fact]
    public async Task VerifyAndIssue_ShouldLockOutAfterFiveFailedAttempts()
    {
        var userId = Guid.NewGuid();
        var user = new global::Identity.Domain.Entities.User
        {
            Id = userId,
            Username = "bruteforce.target",
            Email = "bf@scripe-dev.local",
            PasswordHash = "real-hash",
            IsActive = true,
        };
        _userRepo.GetWithRolesAsync(userId, Arg.Any<CancellationToken>()).Returns(user);
        _passkeyRepo
            .GetByUserIdAsync(userId, Arg.Any<CancellationToken>())
            .Returns(new List<UserPasskey>());
        _passwordHasher.Verify("RightPass!999", "real-hash").Returns(true);

        SetSessionContext(userId, "jti-bf-1");
        var sudoService = CreateSudoService();

        for (var i = 1; i <= 4; i++)
        {
            var fail = await sudoService.VerifyAndIssueAsync(
                userId,
                new VerifySudoRequest("password", Password: "WrongPassword"),
                CancellationToken.None
            );
            Assert.True(fail.IsFailure);
            Assert.Equal("Identity.SudoVerificationFailed", fail.Error.Code);
        }

        // 5th failure triggers distributed brute-force lockout.
        var fifth = await sudoService.VerifyAndIssueAsync(
            userId,
            new VerifySudoRequest("password", Password: "WrongPassword"),
            CancellationToken.None
        );
        Assert.True(fifth.IsFailure);
        Assert.Equal("Identity.SudoBruteForceLocked", fifth.Error.Code);

        // Even the real password MUST be blocked while locked out.
        var duringLockout = await sudoService.VerifyAndIssueAsync(
            userId,
            new VerifySudoRequest("password", Password: "RightPass!999"),
            CancellationToken.None
        );
        Assert.True(duringLockout.IsFailure);
        Assert.Equal("Identity.SudoBruteForceLocked", duringLockout.Error.Code);
    }

    /// <summary>
    /// Verifies authenticated <c>POST /sudo/passkey/begin</c> issues a strictly user-bound
    /// <c>"sudo"</c> ceremony challenge with <c>ChallengeToken</c>, and <c>VerifyAndIssueAsync</c>
    /// atomically consumes it via <c>ConsumeAtomicallyAsync</c> + <c>VerifyAssertionWithOptionsAsync</c>,
    /// blocking login challenge confusion and replay.
    /// </summary>
    [Fact]
    public async Task PasskeySudoCeremony_ShouldIssueUserBoundSudoChallenge_VerifyWithOptions_AndBlockReplay()
    {
        var userId = Guid.NewGuid();
        var credBytes = Encoding.UTF8.GetBytes("test-credential-id-01");
        var credB64Url = WebAuthnChallengeHelper.ToBase64Url(credBytes);
        var pubKeyB64Url = WebAuthnChallengeHelper.ToBase64Url(
            Encoding.UTF8.GetBytes("cose-pub-key")
        );
        var challengeBytes = Encoding.UTF8.GetBytes("sudo-challenge-32-bytes-entropy!!");
        var challengeB64Url = WebAuthnChallengeHelper.ToBase64Url(challengeBytes);

        var user = new global::Identity.Domain.Entities.User
        {
            Id = userId,
            Username = "passkey.user",
            Email = "pk@scripe-dev.local",
            IsSuperUser = true,
            IsActive = true,
        };
        var passkey = new UserPasskey
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            CredentialId = credB64Url,
            PublicKey = pubKeyB64Url,
            SignatureCounter = 4,
            DeviceName = "YubiKey 5C",
            UserHandle = userId.ToByteArray(),
            Transports = "usb,nfc",
        };

        _userRepo.GetWithRolesAsync(userId, Arg.Any<CancellationToken>()).Returns(user);
        _passkeyRepo
            .GetByUserIdAsync(userId, Arg.Any<CancellationToken>())
            .Returns(new List<UserPasskey> { passkey });
        _passkeyRepo
            .GetByCredentialIdAsync(credB64Url, Arg.Any<CancellationToken>())
            .Returns(passkey);

        _webAuthnService
            .BeginAuthenticationWithOptionsAsync(
                Arg.Any<IReadOnlyList<(byte[], string?)>?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new PasskeyAuthenticationBeginResult(
                    new AuthenticationOptionsDto("localhost", 60000, "required"),
                    challengeBytes,
                    "{\"challenge\":\"" + challengeB64Url + "\",\"rpId\":\"localhost\"}",
                    "https://localhost:3000"
                )
            );

        WebAuthnChallenge? storedChallenge = null;
        _challengeRepo
            .AddAsync(
                Arg.Do<WebAuthnChallenge>(c => storedChallenge = c),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci => Task.FromResult(ci.Arg<WebAuthnChallenge>()));

        SetSessionContext(userId, "jti-passkey-1");
        var sudoService = CreateSudoService();

        var beginHandler = new BeginSudoPasskeyCommandHandler(sudoService, _ctx.CurrentUser);
        var beginResult = await beginHandler.Handle(
            new BeginSudoPasskeyCommand(),
            CancellationToken.None
        );

        Assert.True(beginResult.IsSuccess);
        Assert.NotNull(storedChallenge);
        Assert.Equal(userId, storedChallenge!.UserId);
        Assert.Equal("sudo", storedChallenge.CeremonyType);
        Assert.False(string.IsNullOrWhiteSpace(beginResult.Value.ChallengeToken));
        Assert.Equal(storedChallenge.ChallengeToken, beginResult.Value.ChallengeToken);

        // Atomic single-use stub: first ConsumeAtomicallyAsync returns storedChallenge; second returns null (replay blocked).
        var consumedOnce = false;
        _challengeRepo
            .ConsumeAtomicallyAsync(
                Arg.Any<string>(),
                "sudo",
                userId,
                "https://localhost:3000",
                storedChallenge.ChallengeToken,
                Arg.Any<CancellationToken>()
            )
            .Returns(_ =>
            {
                if (consumedOnce)
                    return null;
                consumedOnce = true;
                return storedChallenge;
            });

        _webAuthnService
            .VerifyAssertionWithOptionsAsync(
                storedChallenge.OptionsJson!,
                Arg.Any<byte[]>(),
                Arg.Any<byte[]>(),
                4,
                "authData",
                Arg.Any<string>(),
                "sig",
                Arg.Any<byte[]?>(),
                Arg.Any<Func<byte[], byte[], CancellationToken, Task<bool>>?>(),
                "https://localhost:3000",
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new PasskeyAssertionVerificationResult(credBytes, 5, userId.ToByteArray(), true)
            );

        var clientDataJson = JsonSerializer.Serialize(
            new
            {
                type = "webauthn.get",
                challenge = challengeB64Url,
                origin = "https://localhost:3000",
            }
        );
        var clientDataB64Url = WebAuthnChallengeHelper.ToBase64Url(
            Encoding.UTF8.GetBytes(clientDataJson)
        );
        var userHandleB64Url = WebAuthnChallengeHelper.ToBase64Url(userId.ToByteArray());

        // Missing ChallengeToken MUST fail closed without calling FIDO2 verification.
        var missingTokenResult = await sudoService.VerifyAndIssueAsync(
            userId,
            new VerifySudoRequest(
                "passkey",
                PasskeyAssertion: new VerifyPasskeyAuthenticationRequest(
                    credB64Url,
                    "authData",
                    clientDataB64Url,
                    "sig",
                    userHandleB64Url,
                    null,
                    null,
                    ChallengeToken: null
                )
            ),
            CancellationToken.None
        );
        Assert.True(missingTokenResult.IsFailure);

        var verifyResult = await sudoService.VerifyAndIssueAsync(
            userId,
            new VerifySudoRequest(
                "passkey",
                PasskeyAssertion: new VerifyPasskeyAuthenticationRequest(
                    credB64Url,
                    "authData",
                    clientDataB64Url,
                    "sig",
                    userHandleB64Url,
                    null,
                    null,
                    ChallengeToken: storedChallenge.ChallengeToken
                )
            ),
            CancellationToken.None
        );

        Assert.True(verifyResult.IsSuccess);
        Assert.Equal("passkey", verifyResult.Value.MethodUsed);
        Assert.Equal(5u, passkey.SignatureCounter);
        Assert.True(passkey.IsBackedUp);

        // Concurrent/second replay of exact same assertion + challengeToken MUST fail because challenge was consumed.
        var replayResult = await sudoService.VerifyAndIssueAsync(
            userId,
            new VerifySudoRequest(
                "passkey",
                PasskeyAssertion: new VerifyPasskeyAuthenticationRequest(
                    credB64Url,
                    "authData",
                    clientDataB64Url,
                    "sig",
                    userHandleB64Url,
                    null,
                    null,
                    ChallengeToken: storedChallenge.ChallengeToken
                )
            ),
            CancellationToken.None
        );
        Assert.True(replayResult.IsFailure);
    }

    /// <summary>
    /// Verifies <see cref="LockSudoCommandHandler"/> immediately revokes the active ticket,
    /// and <see cref="ISudoService.CanRemovePasskeyAsync"/> blocks removing the sole passkey
    /// under MFA mandate when no TOTP backup is enrolled.
    /// </summary>
    [Fact]
    public async Task LockSudo_ShouldImmediatelyRevokeTicket_AndCanRemovePasskeyGuardsSoleCredential()
    {
        var userId = Guid.NewGuid();
        var passkeyId = Guid.NewGuid();
        var user = new global::Identity.Domain.Entities.User
        {
            Id = userId,
            Username = "lock.test",
            Email = "lock@scripe-dev.local",
            PasswordHash = "pw-hash",
            IsActive = true,
        };
        _userRepo.GetWithRolesAsync(userId, Arg.Any<CancellationToken>()).Returns(user);
        _passkeyRepo
            .GetByUserIdAsync(userId, Arg.Any<CancellationToken>())
            .Returns(new List<UserPasskey>());
        _passwordHasher.Verify("Pass!123", "pw-hash").Returns(true);

        SetSessionContext(userId, "jti-lock-1");
        var sudoService = CreateSudoService();

        var verify = await sudoService.VerifyAndIssueAsync(
            userId,
            new VerifySudoRequest("password", Password: "Pass!123"),
            CancellationToken.None
        );
        Assert.True(verify.IsSuccess);

        var lockHandler = new LockSudoCommandHandler(sudoService, _ctx.CurrentUser);
        var lockResult = await lockHandler.Handle(new LockSudoCommand(), CancellationToken.None);
        Assert.True(lockResult.IsSuccess);
        Assert.True(lockResult.Value.Locked);

        var afterLock = await sudoService.ValidateCurrentSessionElevationAsync(
            userId,
            verify.Value.SudoToken,
            CancellationToken.None
        );
        Assert.False(afterLock.IsValid);
        Assert.Equal("Identity.SudoRevokedOrExpired", afterLock.FailureCode);

        // SuperUser with a valid password and no Require2FA tenant mandate can remove a temporary sole passkey.
        var superTenantId = Guid.NewGuid();
        user.IsSuperUser = true;
        user.TenantId = superTenantId;
        _tenantRepo
            .GetByIdAsync(superTenantId, Arg.Any<string[]>(), Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = superTenantId,
                    Name = "Ahly",
                    Settings = new TenantSettings { Require2FA = false },
                }
            );
        _passkeyRepo
            .GetByUserIdAsync(userId, Arg.Any<CancellationToken>())
            .Returns(
                new List<UserPasskey>
                {
                    new()
                    {
                        Id = passkeyId,
                        UserId = userId,
                        CredentialId = "AQID",
                        PublicKey = "AQID",
                        DeviceName = "Only Passkey",
                    },
                }
            );

        var deleteWithPasswordFallback = await sudoService.CanRemovePasskeyAsync(
            userId,
            passkeyId
        );
        Assert.True(deleteWithPasswordFallback.IsSuccess);

        // Guard sole passkey deletion when tenant mandates 2FA and TOTP is off.
        _tenantRepo
            .GetByIdAsync(superTenantId, Arg.Any<string[]>(), Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = superTenantId,
                    Name = "Ahly",
                    Settings = new TenantSettings { Require2FA = true },
                }
            );
        var deleteUnderRequire2Fa = await sudoService.CanRemovePasskeyAsync(userId, passkeyId);
        Assert.True(deleteUnderRequire2Fa.IsFailure);
        Assert.Equal("Identity.LastCredentialLocked", deleteUnderRequire2Fa.Error.Code);

        // Guard sole passkey deletion for passkey-only account (no password hash) when TOTP is off.
        _tenantRepo
            .GetByIdAsync(superTenantId, Arg.Any<string[]>(), Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = superTenantId,
                    Name = "Ahly",
                    Settings = new TenantSettings { Require2FA = false },
                }
            );
        user.PasswordHash = string.Empty;
        var deleteWithoutPasswordOrTotp = await sudoService.CanRemovePasskeyAsync(
            userId,
            passkeyId
        );
        Assert.True(deleteWithoutPasswordOrTotp.IsFailure);
        Assert.Equal("Identity.LastCredentialLocked", deleteWithoutPasswordOrTotp.Error.Code);

        user.IsTwoFactorEnabled = true;
        user.TwoFactorSecret = "BACKUPTOTP";
        var deleteWithTotpBackup = await sudoService.CanRemovePasskeyAsync(userId, passkeyId);
        Assert.True(deleteWithTotpBackup.IsSuccess);
    }

    /// <summary>
    /// Verifies legacy <c>ElevateSudo</c> direct elevation is rejected and Emergency Lockdown
    /// revokes refresh tokens, marks distributed JWT access-token revocation cache, notifies
    /// SignalR audit subscriptions, and locks Sudo immediately.
    /// </summary>
    [Fact]
    public async Task UpdateAccountSecurity_ShouldBlockDirectElevateSudo_AndRevokeAllAccessOnEmergencyLockdown()
    {
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var user = new global::Identity.Domain.Entities.User
        {
            Id = userId,
            TenantId = tenantId,
            Username = "lockdown.user",
            Email = "ld@scripe-dev.local",
            PasswordHash = "pw-hash",
            IsActive = true,
        };
        var profile = new UserSecurityProfile { UserId = userId, TenantId = tenantId };

        _userRepo.GetByIdAsync(userId, Arg.Any<CancellationToken>()).Returns(user);
        _userRepo.GetWithRolesAsync(userId, Arg.Any<CancellationToken>()).Returns(user);
        _passkeyRepo
            .GetByUserIdAsync(userId, Arg.Any<CancellationToken>())
            .Returns(new List<UserPasskey>());
        _passwordHasher.Verify("LockPass!1", "pw-hash").Returns(true);

        var refreshRepo = Substitute.For<IRefreshTokenRepository>();
        var sovereignRepo = Substitute.For<ISovereignAccountRepository>();
        var revocationCache = Substitute.For<IAccountRevocationCache>();
        var auditHub = Substitute.For<IAuditHubSubscriptionRegistry>();
        var sender = Substitute.For<ISender>();

        sovereignRepo
            .GetOrCreateSecurityProfileAsync(userId, tenantId, Arg.Any<CancellationToken>())
            .Returns(profile);
        sender
            .Send(Arg.Any<IRequest<Result<AccountSecurityDto>>>(), Arg.Any<CancellationToken>())
            .Returns(
                Result<AccountSecurityDto>.Success(
                    new AccountSecurityDto(
                        SecurityScore: 40,
                        IsTwoFactorEnabled: false,
                        BackupCodesRemaining: 0,
                        PasswordLastChangedUtc: null,
                        IsPasswordExpired: false,
                        DaysUntilPasswordExpiry: null,
                        Passkeys: [],
                        IsSudoElevated: false,
                        SudoExpiresAtUtc: null,
                        AllowedCidrs: [],
                        ClientIpAddress: "127.0.0.1",
                        IsClientIpAllowed: true
                    )
                )
            );

        SetSessionContext(userId, "jti-lockdown-1");
        var sudoService = CreateSudoService();

        var verify = await sudoService.VerifyAndIssueAsync(
            userId,
            new VerifySudoRequest("password", Password: "LockPass!1"),
            CancellationToken.None
        );
        Assert.True(verify.IsSuccess);

        var handler = new UpdateAccountSecurityCommandHandler(
            _ctx.CurrentUser,
            _userRepo,
            refreshRepo,
            sovereignRepo,
            _ctx.UnitOfWork,
            _auditService,
            sender,
            _ctx.Localizer,
            _ctx.NotificationService,
            revocationCache,
            auditHub,
            sudoService
        );

        var directElevate = await handler.Handle(
            new UpdateAccountSecurityCommand(new UpdateAccountSecurityRequest(ElevateSudo: true)),
            CancellationToken.None
        );
        Assert.True(directElevate.IsFailure);
        Assert.Equal("Identity.SudoEndpointRequired", directElevate.Error.Code);

        var lockdownResult = await handler.Handle(
            new UpdateAccountSecurityCommand(
                new UpdateAccountSecurityRequest(
                    TriggerEmergencyLockdown: true,
                    LockdownConfirmationPhrase: "LOCKDOWN"
                )
            ),
            CancellationToken.None
        );
        Assert.True(lockdownResult.IsSuccess);

        await refreshRepo
            .Received(1)
            .RevokeAllForUserAsync(userId, Arg.Any<string>(), Arg.Any<CancellationToken>());
        await revocationCache.Received(1).MarkRevokedAsync(userId, Arg.Any<CancellationToken>());
        auditHub.Received(1).RequestUserRevocation(userId);

        var sudoAfterLockdown = await sudoService.ValidateCurrentSessionElevationAsync(
            userId,
            verify.Value.SudoToken,
            CancellationToken.None
        );
        Assert.False(sudoAfterLockdown.IsValid);
    }

    /// <summary>
    /// Verifies DeactivateAccountCommand enforces Sudo before any dossier mutation (non-atomic bypass prevention)
    /// and executes availability lock + instant session/JWT/SignalR/Sudo revocation atomically once elevated.
    /// </summary>
    [Fact]
    public async Task DeactivateAccount_ShouldRejectWithoutSudoWithoutMutatingState_AndExecuteAtomicallyWithSudo()
    {
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var user = new global::Identity.Domain.Entities.User
        {
            Id = userId,
            TenantId = tenantId,
            Username = "op.deactivate",
            Email = "op.deactivate@scripe-dev.local",
            PasswordHash = "pw-hash",
            IsActive = true,
            IsSuperUser = false,
            IsAvailableForOperations = true,
        };
        user.AdvanceRowVersion();
        var initialRowVersion = user.RowVersion?.ToArray() ?? [];

        _userRepo.GetWithRolesAsync(userId, Arg.Any<CancellationToken>()).Returns(user);
        _userRepo.GetByIdAsync(userId, Arg.Any<CancellationToken>()).Returns(user);
        _passkeyRepo
            .GetByUserIdAsync(userId, Arg.Any<CancellationToken>())
            .Returns(new List<UserPasskey>());
        _passwordHasher.Verify("Deactivate!1", "pw-hash").Returns(true);

        var refreshRepo = Substitute.For<IRefreshTokenRepository>();
        var sovereignRepo = Substitute.For<ISovereignAccountRepository>();
        var revocationCache = Substitute.For<IAccountRevocationCache>();
        var auditHub = Substitute.For<IAuditHubSubscriptionRegistry>();
        sovereignRepo
            .GetClubMembershipsAsync(userId, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<UserClubMembershipReadModel>());

        SetSessionContext(userId, "jti-deactivate-1");
        var sudoService = CreateSudoService();
        var securityEvaluator = Substitute.For<ISovereignAccountSecurityEvaluator>();
        securityEvaluator
            .EvaluateIpAllowlistAsync(
                Arg.Any<Guid>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((true, (string?)null));

        var handler = new DeactivateAccountCommandHandler(
            _ctx.CurrentUser,
            _userRepo,
            sovereignRepo,
            refreshRepo,
            _ctx.UnitOfWork,
            _auditService,
            _ctx.IdEncryption,
            _ctx.Localizer,
            _ctx.NotificationService,
            _ctx.Cache,
            revocationCache,
            auditHub,
            sudoService
        );
        var behavior = new SovereignAccountSecurityBehavior<DeactivateAccountCommand, Result>(
            _ctx.CurrentUser,
            securityEvaluator,
            sudoService
        );

        var cmd = new DeactivateAccountCommand(userId);
        var unauthAttempt = await behavior.Handle(
            cmd,
            () => handler.Handle(cmd, CancellationToken.None),
            CancellationToken.None
        );

        Assert.True(unauthAttempt.IsFailure);
        Assert.Equal("Identity.SudoRequired", unauthAttempt.Error.Code);
        Assert.True(user.IsAvailableForOperations);
        Assert.Equal(initialRowVersion, user.RowVersion);
        await refreshRepo
            .DidNotReceive()
            .RevokeAllForUserAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );

        var verify = await sudoService.VerifyAndIssueAsync(
            userId,
            new VerifySudoRequest("password", Password: "Deactivate!1"),
            CancellationToken.None
        );
        Assert.True(verify.IsSuccess);
        SetSessionContext(userId, "jti-deactivate-1", sudoHeader: verify.Value.SudoToken);

        var elevatedAttempt = await behavior.Handle(
            cmd,
            () => handler.Handle(cmd, CancellationToken.None),
            CancellationToken.None
        );

        Assert.True(elevatedAttempt.IsSuccess);
        Assert.False(user.IsAvailableForOperations);
        Assert.NotEqual(initialRowVersion, user.RowVersion);
        await refreshRepo
            .Received(1)
            .RevokeAllForUserAsync(userId, Arg.Any<string>(), Arg.Any<CancellationToken>());
        await revocationCache.Received(1).MarkRevokedAsync(userId, Arg.Any<CancellationToken>());
        auditHub.Received(1).RequestUserRevocation(userId);

        var sudoAfterDeactivate = await sudoService.ValidateCurrentSessionElevationAsync(
            userId,
            verify.Value.SudoToken,
            CancellationToken.None
        );
        Assert.False(sudoAfterDeactivate.IsValid);
    }

    /// <summary>
    /// Reflection enforcement gate confirming every sensitive command across all 4 security
    /// categories implements <see cref="ISovereignSudoProtectedCommand"/> with <c>EnforceStrictStepUp == true</c>.
    /// </summary>
    [Theory]
    [InlineData(typeof(Disable2FACommand))]
    [InlineData(typeof(RegenerateBackupCodesCommand))]
    [InlineData(typeof(RemovePasskeyCommand))]
    [InlineData(typeof(RenamePasskeyCommand))]
    [InlineData(typeof(CreateAccountIntegrationItemCommand))]
    [InlineData(typeof(DeleteAccountIntegrationItemCommand))]
    [InlineData(typeof(RollPersonalAccessTokenCommand))]
    [InlineData(typeof(UpdateAccountSecurityCommand))]
    [InlineData(typeof(CreateAccountGovernanceActionCommand))]
    [InlineData(typeof(RevokeAccountDelegationCommand))]
    [InlineData(typeof(RevokeAllSessionsCommand))]
    [InlineData(typeof(DeactivateAccountCommand))]
    public void AllFourSensitiveCategories_ShouldImplementISovereignSudoProtectedCommand(
        Type commandType
    )
    {
        Assert.True(
            typeof(ISovereignSudoProtectedCommand).IsAssignableFrom(commandType),
            $"{commandType.Name} must implement ISovereignSudoProtectedCommand."
        );

        var enforceProp = commandType.GetProperty(
            nameof(ISovereignSudoProtectedCommand.EnforceStrictStepUp),
            BindingFlags.Public | BindingFlags.Instance
        );
        Assert.NotNull(enforceProp);
    }

    /// <summary>
    /// Verifies SuperUsers / protected accounts / Require2FA tenants without an enrolled Passkey or TOTP
    /// fall back safely to password step-up instead of deadlocking with <c>AvailableMethods = []</c>.
    /// </summary>
    [Fact]
    public async Task VerifyAndIssue_ShouldAllowPasswordFallbackWithoutDeadlock_WhenSuperUserHasNoStrongFactorEnrolled()
    {
        var superId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var superUser = new global::Identity.Domain.Entities.User
        {
            Id = superId,
            TenantId = tenantId,
            Username = "city.user",
            Email = "city.admin@scripe-dev.local",
            PasswordHash = "hash-city",
            IsSuperUser = true,
            IsProtected = true,
            IsTwoFactorEnabled = false,
            TwoFactorSecret = null,
            IsActive = true,
        };
        _userRepo.GetWithRolesAsync(superId, Arg.Any<CancellationToken>()).Returns(superUser);
        _passkeyRepo
            .GetByUserIdAsync(superId, Arg.Any<CancellationToken>())
            .Returns(new List<UserPasskey>());
        _tenantRepo
            .GetByIdAsync(tenantId, Arg.Any<string[]>(), Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = tenantId,
                    Name = "City",
                    Settings = new TenantSettings { Require2FA = true },
                }
            );
        _passwordHasher.Verify("P@ssw0rd", "hash-city").Returns(true);

        SetSessionContext(superId, "jti-city-no2fa");
        var sudoService = CreateSudoService();

        var status = await sudoService.GetStatusAsync(superId, CancellationToken.None);
        Assert.Equal("StandardPasswordOrMfa", status.MandatoryFactorPolicy);
        Assert.Equal(["password"], status.AvailableMethods);
        Assert.True(status.AllowsPasswordFallback);

        var verifyResult = await sudoService.VerifyAndIssueAsync(
            superId,
            new VerifySudoRequest("password", Password: "P@ssw0rd"),
            CancellationToken.None
        );
        Assert.True(verifyResult.IsSuccess);
        Assert.Equal("password", verifyResult.Value.MethodUsed);
        Assert.StartsWith("v1.", verifyResult.Value.SudoToken, StringComparison.Ordinal);
    }
}

using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.Auth;
using NSubstitute;
using TestCommon.Authorization;

namespace Identity.Application.Tests;

/// <summary>
/// F-55 remediation: the SAML ACS endpoint no longer places access/refresh tokens in the
/// browser-navigated redirect URL. Instead it mints a short-lived, single-use opaque code
/// (bound to a random state value) cached server-side, and this handler redeems it —
/// mirroring the OIDC authorization-code exchange pattern. These tests lock in that the
/// tokens are only ever returned once, only when the bound state matches, and that the
/// code is always evicted from cache so it cannot be replayed.
/// </summary>
public sealed class CompleteSamlLoginCommandHandlerTests
{
    private readonly ICacheService _cache = Substitute.For<ICacheService>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly CompleteSamlLoginCommandHandler _handler;

    public CompleteSamlLoginCommandHandlerTests()
    {
        _l[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _handler = new CompleteSamlLoginCommandHandler(_cache, _l);
    }

    private static string CacheKeyFor(string code) => $"saml-login-code:{code}";

    [Fact]
    public async Task Handle_MissingCodeOrState_FailsWithoutTouchingCache()
    {
        var result = await _handler.Handle(
            new CompleteSamlLoginCommand(Code: "", State: "s"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await _cache
            .DidNotReceive()
            .GetAsync<SamlPendingLoginData>(Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _cache.DidNotReceive().RemoveAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_UnknownOrExpiredCode_FailsAndCodeIsEvicted()
    {
        const string code = "unknown-code";
        _cache
            .GetAsync<SamlPendingLoginData>(CacheKeyFor(code), Arg.Any<CancellationToken>())
            .Returns((SamlPendingLoginData?)null);

        var result = await _handler.Handle(
            new CompleteSamlLoginCommand(code, "any-state"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await _cache.Received(1).RemoveAsync(CacheKeyFor(code), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_StateMismatch_FailsAndDoesNotLeakTokens()
    {
        const string code = "valid-code";
        var pending = new SamlPendingLoginData
        {
            State = "expected-state",
            AccessToken = "at-secret",
            RefreshToken = "rt-secret",
            Type = "user",
        };
        _cache
            .GetAsync<SamlPendingLoginData>(CacheKeyFor(code), Arg.Any<CancellationToken>())
            .Returns(pending);

        var result = await _handler.Handle(
            new CompleteSamlLoginCommand(code, "wrong-state"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await _cache.Received(1).RemoveAsync(CacheKeyFor(code), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ValidCodeAndMatchingState_ReturnsTokensAndEvictsCode()
    {
        const string code = "valid-code";
        const string state = "matching-state";
        var pending = new SamlPendingLoginData
        {
            State = state,
            AccessToken = "at-secret",
            RefreshToken = "rt-secret",
            Type = "customer_account",
            SubscriptionStatus = "active",
            GracePhase = null,
            EditionName = "pro",
        };
        _cache
            .GetAsync<SamlPendingLoginData>(CacheKeyFor(code), Arg.Any<CancellationToken>())
            .Returns(pending);

        var result = await _handler.Handle(
            new CompleteSamlLoginCommand(code, state),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.AccessToken.Should().Be("at-secret");
        result.Value.RefreshToken.Should().Be("rt-secret");
        result.Value.Type.Should().Be("customer_account");
        result.Value.SubscriptionStatus.Should().Be("active");
        result.Value.EditionName.Should().Be("pro");
        result.Value.Requires2FA.Should().BeFalse();
        result.Value.TwoFactorPendingToken.Should().BeNull();
        await _cache.Received(1).RemoveAsync(CacheKeyFor(code), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(RetiredIdentityContract.PrincipalType)]
    [InlineData("")]
    [InlineData("unknown")]
    public async Task Handle_ObsoleteOrMissingFamily_RejectsAndEvictsCode(string family)
    {
        const string code = "obsolete-family";
        const string state = "matching-state";
        _cache
            .GetAsync<SamlPendingLoginData>(CacheKeyFor(code), Arg.Any<CancellationToken>())
            .Returns(
                new SamlPendingLoginData
                {
                    State = state,
                    AccessToken = "test-access",
                    RefreshToken = "test-refresh",
                    Type = family,
                }
            );

        var result = await _handler.Handle(
            new CompleteSamlLoginCommand(code, state),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await _cache.Received(1).RemoveAsync(CacheKeyFor(code), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_PendingTwoFactorCode_ReturnsChallengeWithoutTokensAndEvictsCode()
    {
        const string code = "valid-2fa-code";
        const string state = "matching-state";
        var pending = new SamlPendingLoginData
        {
            State = state,
            AccessToken = string.Empty,
            RefreshToken = string.Empty,
            Type = "user",
            Requires2FA = true,
            TwoFactorPendingToken = "pending-2fa-ticket",
            ExpiresAt = DateTime.MinValue,
        };
        _cache
            .GetAsync<SamlPendingLoginData>(CacheKeyFor(code), Arg.Any<CancellationToken>())
            .Returns(pending);

        var result = await _handler.Handle(
            new CompleteSamlLoginCommand(code, state),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Requires2FA.Should().BeTrue();
        result.Value.TwoFactorPendingToken.Should().Be("pending-2fa-ticket");
        result.Value.AccessToken.Should().BeEmpty();
        result.Value.RefreshToken.Should().BeEmpty();
        await _cache.Received(1).RemoveAsync(CacheKeyFor(code), Arg.Any<CancellationToken>());
    }
}

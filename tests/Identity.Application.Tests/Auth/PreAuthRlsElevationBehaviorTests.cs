using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Identity.Application.Abstractions;
using Identity.Application.Behaviors;
using Identity.Application.Commands.Account;
using Identity.Application.Commands.User;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.Auth;
using Identity.Application.Queries.Account;
using Identity.Application.Queries.GetOidcProfileClaims;
using Identity.Application.Queries.Tenant;
using Identity.Application.Queries.ValidateOidcClientCredentials;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests.Auth;

/// <summary>
/// Verifies that <see cref="PreAuthRlsElevationBehavior{TRequest,TResponse}"/> and
/// <see cref="SovereignAccountSecurityBehavior{TRequest,TResponse}"/> enforce explicit marker-based
/// RLS elevation boundaries without leaking elevation to authenticated tenant commands.
/// </summary>
public sealed class PreAuthRlsElevationBehaviorTests
{
    [Fact]
    public async Task Handle_ShouldOpenAndDisposePreAuthElevation_ForOptedInPreAuthRequest()
    {
        var elevation = Substitute.For<IRlsElevationScope>();
        var disposable = Substitute.For<IDisposable>();
        elevation.Begin(RlsElevationReason.PreAuthLookup, Arg.Any<string>()).Returns(disposable);

        var behavior = new PreAuthRlsElevationBehavior<UserLoginCommand, Result<TokenResponse>>(
            elevation
        );
        var command = new UserLoginCommand("admin@example.com", "Secret!123", null, null, null);
        var called = false;

        var result = await behavior.Handle(
            command,
            () =>
            {
                called = true;
                elevation
                    .Received(1)
                    .Begin(
                        RlsElevationReason.PreAuthLookup,
                        $"PreAuth.{nameof(UserLoginCommand)}"
                    );
                disposable.DidNotReceive().Dispose();
                return Task.FromResult(Result.Failure<TokenResponse>(Error.Unauthorized("x", "y")));
            },
            CancellationToken.None
        );

        called.Should().BeTrue();
        result.IsFailure.Should().BeTrue();
        disposable.Received(1).Dispose();
    }

    [Fact]
    public async Task Handle_ShouldSkipPreAuthElevation_WhenCallerIsAlreadyAuthenticated()
    {
        var elevation = Substitute.For<IRlsElevationScope>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsAuthenticated.Returns(true);

        var behavior = new PreAuthRlsElevationBehavior<UserLoginCommand, Result<TokenResponse>>(
            elevation,
            currentUser
        );
        var command = new UserLoginCommand("admin@example.com", "Secret!123", null, null, null);

        var result = await behavior.Handle(
            command,
            () => Task.FromResult(Result.Failure<TokenResponse>(Error.Unauthorized("x", "y"))),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        elevation.DidNotReceiveWithAnyArgs().Begin(default, default!);
    }

    [Fact]
    public async Task Handle_ShouldNotElevate_ForAuthenticatedTenantCommand()
    {
        var elevation = Substitute.For<IRlsElevationScope>();
        var behavior = new PreAuthRlsElevationBehavior<Confirm2FACommand, Result>(elevation);
        var command = new Confirm2FACommand(Guid.NewGuid(), "123456");

        var result = await behavior.Handle(
            command,
            () => Task.FromResult(Result.Success()),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        elevation.DidNotReceiveWithAnyArgs().Begin(default, default!);
    }

    [Fact]
    public void AllowAnonymousAuthCommands_ShouldImplementPreAuthMarker_AndAuthenticatedCommandsShouldNot()
    {
        typeof(IPreAuthRlsRequest).IsAssignableFrom(typeof(UserLoginCommand)).Should().BeTrue();
        typeof(IPreAuthRlsRequest).IsAssignableFrom(typeof(RefreshTokenCommand)).Should().BeTrue();
        typeof(IPreAuthRlsRequest).IsAssignableFrom(typeof(Verify2FACommand)).Should().BeTrue();
        typeof(IPreAuthRlsRequest)
            .IsAssignableFrom(typeof(VerifyCustomerAccount2FACommand))
            .Should()
            .BeTrue();
        typeof(IPreAuthRlsRequest)
            .IsAssignableFrom(typeof(ActivateAccountCommand))
            .Should()
            .BeTrue();
        typeof(IPreAuthRlsRequest)
            .IsAssignableFrom(typeof(GetOidcProfileClaimsQuery))
            .Should()
            .BeTrue();
        typeof(IPreAuthRlsRequest)
            .IsAssignableFrom(typeof(ResolveTenantByDomainQuery))
            .Should()
            .BeTrue();
        typeof(IPreAuthRlsRequest)
            .IsAssignableFrom(typeof(ValidateOidcClientCredentialsQuery))
            .Should()
            .BeTrue();

        typeof(IPreAuthRlsRequest).IsAssignableFrom(typeof(Confirm2FACommand)).Should().BeFalse();
        typeof(IPreAuthRlsRequest).IsAssignableFrom(typeof(Disable2FACommand)).Should().BeFalse();
        typeof(IPreAuthRlsRequest).IsAssignableFrom(typeof(DeleteUserCommand)).Should().BeFalse();
    }

    [Fact]
    public async Task SovereignBehavior_ShouldElevateOnlyForExplicitSelfAccountMarker()
    {
        var adminId = Guid.NewGuid();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(adminId);
        currentUser.IpAddress.Returns("203.0.113.10");

        var evaluator = Substitute.For<ISovereignAccountSecurityEvaluator>();
        evaluator
            .EvaluateIpAllowlistAsync(adminId, "203.0.113.10", Arg.Any<CancellationToken>())
            .Returns((true, (string?)null));
        var sudo = Substitute.For<ISudoService>();
        var elevation = Substitute.For<IRlsElevationScope>();
        var disposable = Substitute.For<IDisposable>();
        elevation
            .Begin(RlsElevationReason.SovereignSelfAccount, Arg.Any<string>())
            .Returns(disposable);

        var sovereignBehavior = new SovereignAccountSecurityBehavior<
            GetAccountSecurityQuery,
            Result<Identity.Application.DTOs.Account.AccountSecurityDto>
        >(currentUser, evaluator, sudo, elevation);

        await sovereignBehavior.Handle(
            new GetAccountSecurityQuery(),
            () =>
                Task.FromResult(
                    Result.Failure<Identity.Application.DTOs.Account.AccountSecurityDto>(
                        Error.NotFound("x", "y")
                    )
                ),
            CancellationToken.None
        );

        elevation
            .Received(1)
            .Begin(
                RlsElevationReason.SovereignSelfAccount,
                "SovereignAccount.GetAccountSecurityQuery"
            );
        disposable.Received(1).Dispose();

        // Non-marker request MUST NOT receive SovereignSelfAccount elevation
        elevation.ClearReceivedCalls();
        var nonMarkerBehavior = new SovereignAccountSecurityBehavior<Confirm2FACommand, Result>(
            currentUser,
            evaluator,
            sudo,
            elevation
        );

        await nonMarkerBehavior.Handle(
            new Confirm2FACommand(adminId, "123456"),
            () => Task.FromResult(Result.Success()),
            CancellationToken.None
        );

        elevation.DidNotReceiveWithAnyArgs().Begin(default, default!);
        typeof(ISovereignSelfAccountRequest)
            .IsAssignableFrom(typeof(UpdateAccountSecurityCommand))
            .Should()
            .BeTrue();
    }
}

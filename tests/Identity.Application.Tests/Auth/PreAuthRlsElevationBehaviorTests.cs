using AstraFlow.Assertions;
using Core.Application.Common;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Identity.Application.Abstractions;
using Identity.Application.Behaviors;
using Identity.Application.Commands.Admin;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.Auth;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests.Auth;

/// <summary>
/// Verifies that <see cref="PreAuthRlsElevationBehavior{TRequest,TResponse}"/> opens a scoped
/// <see cref="RlsElevationReason.PreAuthLookup"/> frame strictly for <see cref="IPreAuthRlsRequest"/>
/// requests and never elevates authenticated tenant-scoped commands.
/// </summary>
public sealed class PreAuthRlsElevationBehaviorTests
{
    [Fact]
    public async Task Handle_ShouldOpenAndDisposePreAuthElevation_ForOptedInPreAuthRequest()
    {
        var elevation = Substitute.For<IRlsElevationScope>();
        var disposable = Substitute.For<IDisposable>();
        elevation
            .Begin(RlsElevationReason.PreAuthLookup, Arg.Any<string>())
            .Returns(disposable);

        var behavior = new PreAuthRlsElevationBehavior<AdminLoginCommand, Result<TokenResponse>>(
            elevation
        );
        var command = new AdminLoginCommand("admin@example.com", "Secret!123", null, null, null);
        var called = false;

        var result = await behavior.Handle(
            command,
            () =>
            {
                called = true;
                elevation
                    .Received(1)
                    .Begin(RlsElevationReason.PreAuthLookup, "PreAuth.AdminLoginCommand");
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
        typeof(IPreAuthRlsRequest).IsAssignableFrom(typeof(AdminLoginCommand)).Should().BeTrue();
        typeof(IPreAuthRlsRequest).IsAssignableFrom(typeof(RefreshTokenCommand)).Should().BeTrue();
        typeof(IPreAuthRlsRequest).IsAssignableFrom(typeof(Verify2FACommand)).Should().BeTrue();
        typeof(IPreAuthRlsRequest).IsAssignableFrom(typeof(VerifyUser2FACommand)).Should().BeTrue();
        typeof(IPreAuthRlsRequest).IsAssignableFrom(typeof(ActivateAccountCommand)).Should().BeTrue();

        typeof(IPreAuthRlsRequest).IsAssignableFrom(typeof(Confirm2FACommand)).Should().BeFalse();
        typeof(IPreAuthRlsRequest).IsAssignableFrom(typeof(Disable2FACommand)).Should().BeFalse();
        typeof(IPreAuthRlsRequest).IsAssignableFrom(typeof(DeleteAdminCommand)).Should().BeFalse();
    }
}

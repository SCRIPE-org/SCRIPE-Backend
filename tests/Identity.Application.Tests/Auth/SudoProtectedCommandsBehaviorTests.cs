using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Application.Behaviors;
using Identity.Application.Commands.Account;
using Identity.Application.Commands.Admin;
using Identity.Application.Commands.Auth;
using Identity.Application.Commands.IdentityProvider;
using Identity.Application.Commands.OAuthApplication;
using Identity.Application.DTOs.Account;
using Identity.Application.DTOs.Auth;
using Identity.Application.DTOs.OAuthApplication;
using Xunit;

namespace Identity.Application.Tests.Auth;

/// <summary>
/// Behavior-level SUDO-02 enforcement tests confirming all newly step-up protected commands return
/// <c>403 Identity.SudoRequired</c> without calling their inner handler when Sudo is not elevated.
/// </summary>
public sealed class SudoProtectedCommandsBehaviorTests
{
    [Fact]
    public async Task AllNewlyProtectedCommands_ShouldReturn403SudoRequired_WhenNotElevated()
    {
        var adminId = Guid.NewGuid();
        var (cu, eval, sudo) = SudoCommandCoverageReflectionTests.CreateSecurityMocks(
            adminId,
            false
        );

        await AssertBlockedAsync(new RevokeSessionCommand(adminId, "tok-1"), cu, eval, sudo);
        await AssertBlockedAsync<ChangeAdminPasswordCommand, TokenResponse>(
            new ChangeAdminPasswordCommand(adminId.ToString(), "Old!Pass1", "New!Pass2"),
            cu,
            eval,
            sudo
        );
        await AssertBlockedAsync<UpdateAccountDossierCommand, AccountDossierDto>(
            new UpdateAccountDossierCommand(adminId, "First", "Last", null),
            cu,
            eval,
            sudo
        );
        await AssertBlockedAsync(new TransferProtectionCommand("enc-target-admin"), cu, eval, sudo);
        await AssertBlockedAsync<CreateIdentityProviderCommand, string>(
            new CreateIdentityProviderCommand(
                "Okta",
                "okta",
                "oidc",
                "https://idp.example.com",
                null,
                null,
                null,
                "cid",
                "secret",
                "openid",
                null,
                null,
                null,
                null,
                null,
                true,
                false,
                null,
                null,
                null,
                1
            ),
            cu,
            eval,
            sudo
        );
        await AssertBlockedAsync(
            new UpdateIdentityProviderCommand(
                "idp-1",
                "Okta 2",
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null
            ),
            cu,
            eval,
            sudo
        );
        await AssertBlockedAsync(new DeleteIdentityProviderCommand("idp-1"), cu, eval, sudo);
        await AssertBlockedAsync<CreateOAuthApplicationCommand, CreateOAuthApplicationResult>(
            new CreateOAuthApplicationCommand(
                "App",
                "oidc",
                null,
                null,
                null,
                "confidential",
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null
            ),
            cu,
            eval,
            sudo
        );
        await AssertBlockedAsync(
            new UpdateOAuthApplicationCommand(
                "app-1",
                "App 2",
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null
            ),
            cu,
            eval,
            sudo
        );
        await AssertBlockedAsync(new DeleteOAuthApplicationCommand("app-1"), cu, eval, sudo);
        await AssertBlockedAsync<RegenerateOAuthSecretCommand, RegenerateOAuthSecretResult>(
            new RegenerateOAuthSecretCommand("app-1"),
            cu,
            eval,
            sudo
        );
        await AssertBlockedAsync<CreateAccountPlanActionCommand, AccountPlanDto>(
            new CreateAccountPlanActionCommand(
                new CreateAccountPlanActionRequest("RotateSupportPin")
            ),
            cu,
            eval,
            sudo
        );
    }

    private static async Task AssertBlockedAsync<TCommand>(
        TCommand command,
        ICurrentUser cu,
        ISovereignAccountSecurityEvaluator eval,
        ISudoService sudo
    )
        where TCommand : ICommand
    {
        var behavior = new SovereignAccountSecurityBehavior<TCommand, Result>(cu, eval, sudo);
        var nextCalled = false;
        var result = await behavior.Handle(
            command,
            () =>
            {
                nextCalled = true;
                return Task.FromResult(Result.Success());
            },
            CancellationToken.None
        );
        result.IsFailure.Should().BeTrue($"{typeof(TCommand).Name} must be blocked without Sudo.");
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be("Identity.SudoRequired");
        nextCalled.Should().BeFalse();
    }

    private static async Task AssertBlockedAsync<TCommand, TResponse>(
        TCommand command,
        ICurrentUser cu,
        ISovereignAccountSecurityEvaluator eval,
        ISudoService sudo
    )
        where TCommand : ICommand<TResponse>
    {
        var behavior = new SovereignAccountSecurityBehavior<TCommand, Result<TResponse>>(
            cu,
            eval,
            sudo
        );
        var nextCalled = false;
        var result = await behavior.Handle(
            command,
            () =>
            {
                nextCalled = true;
                return Task.FromResult(
                    Result.Failure<TResponse>(Error.Forbidden("unused", "unused"))
                );
            },
            CancellationToken.None
        );
        result.IsFailure.Should().BeTrue($"{typeof(TCommand).Name} must be blocked without Sudo.");
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be("Identity.SudoRequired");
        nextCalled.Should().BeFalse();
    }
}

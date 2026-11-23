using System.Reflection;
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
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests.Auth;

/// <summary>
/// Reflection coverage and conditional enforcement tests for SUDO-02 verifying sensitive
/// mutations implement <see cref="ISovereignSudoProtectedCommand"/> and block non-PIN plan actions
/// ONLY on <c>RotateSupportPin</c>.
/// </summary>
public sealed class SudoCommandCoverageReflectionTests
{
    [Theory]
    [InlineData(typeof(RevokeSessionCommand))]
    [InlineData(typeof(ChangeAdminPasswordCommand))]
    [InlineData(typeof(UpdateAccountDossierCommand))]
    [InlineData(typeof(TransferProtectionCommand))]
    [InlineData(typeof(CreateIdentityProviderCommand))]
    [InlineData(typeof(UpdateIdentityProviderCommand))]
    [InlineData(typeof(DeleteIdentityProviderCommand))]
    [InlineData(typeof(CreateOAuthApplicationCommand))]
    [InlineData(typeof(UpdateOAuthApplicationCommand))]
    [InlineData(typeof(DeleteOAuthApplicationCommand))]
    [InlineData(typeof(RegenerateOAuthSecretCommand))]
    [InlineData(typeof(CreateAccountPlanActionCommand))]
    public void SensitiveAccountSecurityCommands_ShouldImplementISovereignSudoProtectedCommand(
        Type commandType
    )
    {
        typeof(ISovereignSudoProtectedCommand)
            .IsAssignableFrom(commandType)
            .Should()
            .BeTrue($"{commandType.Name} must implement ISovereignSudoProtectedCommand.");

        commandType
            .GetProperty(
                nameof(ISovereignSudoProtectedCommand.EnforceStrictStepUp),
                BindingFlags.Public | BindingFlags.Instance
            )
            .Should()
            .NotBeNull();
    }

    [Fact]
    public void CreateAccountPlanActionCommand_ShouldEnforceStrictStepUp_OnlyForRotateSupportPin()
    {
        new CreateAccountPlanActionCommand(
            new CreateAccountPlanActionRequest("RotateSupportPin")
        )
            .EnforceStrictStepUp.Should()
            .BeTrue();
        new CreateAccountPlanActionCommand(
            new CreateAccountPlanActionRequest("rotatesupportpin")
        )
            .EnforceStrictStepUp.Should()
            .BeTrue();
        new CreateAccountPlanActionCommand(
            new CreateAccountPlanActionRequest("RequestEditionUpgrade", "sports-pro")
        )
            .EnforceStrictStepUp.Should()
            .BeFalse();
    }

    [Fact]
    public async Task CreateAccountPlanActionCommand_NonPinAction_ShouldSucceedWithoutSudo()
    {
        var adminId = Guid.NewGuid();
        var (currentUser, evaluator, sudo) = CreateSecurityMocks(adminId, elevated: false);
        var behavior = new SovereignAccountSecurityBehavior<
            CreateAccountPlanActionCommand,
            Result<AccountPlanDto>
        >(currentUser, evaluator, sudo);

        var nextCalled = false;
        var expected = new AccountPlanDto(
            IsPlatformSovereign: false,
            EditionId: "sports-pro",
            EditionDisplayName: "Sports Pro",
            TierTagline: "Enterprise",
            SubscriptionStatus: "Active",
            ContractRenewsAtUtc: DateTime.UtcNow.AddDays(30),
            DaysRemainingInTerm: 30,
            AssignedSeatType: "FullAdmin",
            SlaTierLabel: "99.9%",
            SupportVerificationPin: null,
            SupportPinExpiresAtUtc: null,
            Capabilities: Array.Empty<AccountModuleCapabilityDto>(),
            Quotas: Array.Empty<AccountQuotaUtilizationDto>()
        );

        var result = await behavior.Handle(
            new CreateAccountPlanActionCommand(
                new CreateAccountPlanActionRequest("RequestEditionUpgrade", "sports-enterprise")
            ),
            () =>
            {
                nextCalled = true;
                return Task.FromResult(Result.Success(expected));
            },
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeSameAs(expected);
        nextCalled.Should().BeTrue();
        await sudo.DidNotReceive()
            .ValidateCurrentSessionElevationAsync(
                Arg.Any<Guid>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            );
    }

    internal static (
        ICurrentUser CurrentUser,
        ISovereignAccountSecurityEvaluator Evaluator,
        ISudoService Sudo
    ) CreateSecurityMocks(Guid adminId, bool elevated)
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(adminId);
        currentUser.IpAddress.Returns("127.0.0.1");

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
                elevated
                    ? new SudoValidationOutcome(
                        true,
                        null,
                        null,
                        "passkey",
                        DateTime.UtcNow.AddMinutes(10)
                    )
                    : new SudoValidationOutcome(
                        false,
                        "Identity.SudoRequired",
                        "Cryptographic X-Sudo-Token or step-up verification ticket is required.",
                        null,
                        null
                    )
            );

        return (currentUser, evaluator, sudo);
    }
}

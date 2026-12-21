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
using Identity.Application.Commands.Role;
using Identity.Application.Commands.Tenant;
using Identity.Application.DTOs.Account;
using Identity.Application.DTOs.Auth;
using Identity.Application.DTOs.OAuthApplication;
using Identity.Application.DTOs.Role;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests.Auth;

/// <summary>
/// Reflection coverage, conditional enforcement, and fail-closed CIDR allowlist tests verifying
/// sensitive mutations implement <see cref="ISovereignSudoProtectedCommand"/> and block
/// step-up/IP bypasses accurately.
/// </summary>
public sealed class SudoCommandCoverageReflectionTests
{
    [Theory]
    [InlineData(typeof(RevokeSessionCommand))]
    [InlineData(typeof(ChangeAdminPasswordCommand))]
    [InlineData(typeof(ResetAdminPasswordCommand))]
    [InlineData(typeof(ResetAdminMfaCommand))]
    [InlineData(typeof(Identity.Application.Commands.CustomerAccount.UnlockCustomerAccountCommand))]
    [InlineData(typeof(AssignRoleToAdminCommand))]
    [InlineData(typeof(SyncAdminRolesCommand))]
    [InlineData(typeof(AssignPermissionsToRoleCommand))]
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
    [InlineData(typeof(UpdateCurrentTenantSettingsCommand))]
    [InlineData(typeof(UpdateTenantSettingsCommand))]
    [InlineData(typeof(UpdateCurrentTenantSecurityPolicyCommand))]
    [InlineData(typeof(UpdateTenantSecurityPolicyCommand))]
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
        new CreateAccountPlanActionCommand(new CreateAccountPlanActionRequest("RotateSupportPin"))
            .EnforceStrictStepUp.Should()
            .BeTrue();
        new CreateAccountPlanActionCommand(new CreateAccountPlanActionRequest("rotatesupportpin"))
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

    [Fact]
    public async Task AdminRoleAndPasswordCommands_ShouldAlwaysEnforceStrictStepUp()
    {
        new ResetAdminPasswordCommand("enc-admin", "Suspected compromise")
            .EnforceStrictStepUp.Should()
            .BeTrue();
        new ResetAdminMfaCommand("enc-admin", "Lost authenticator")
            .EnforceStrictStepUp.Should()
            .BeTrue();
        new Identity.Application.Commands.CustomerAccount.UnlockCustomerAccountCommand(
            "enc-user",
            "Verified identity"
        )
            .EnforceStrictStepUp.Should()
            .BeTrue();
        new AssignRoleToAdminCommand("enc-admin", "enc-role", null)
            .EnforceStrictStepUp.Should()
            .BeTrue();
        new SyncAdminRolesCommand("enc-admin", Array.Empty<RoleAssignmentDto>())
            .EnforceStrictStepUp.Should()
            .BeTrue();
        var assignPermsCmd = new AssignPermissionsToRoleCommand(
            "enc-role",
            Array.Empty<PermissionAssignment>()
        )
        {
            StepUpToken = "sudo-tok-1",
        };
        assignPermsCmd.EnforceStrictStepUp.Should().BeTrue();

        var adminId = Guid.NewGuid();
        var (unauthUser, unauthEval, unauthSudo) = CreateSecurityMocks(adminId, elevated: false);
        var blockedBehavior = new SovereignAccountSecurityBehavior<
            AssignPermissionsToRoleCommand,
            Result<bool>
        >(unauthUser, unauthEval, unauthSudo);
        var blockedResult = await blockedBehavior.Handle(
            assignPermsCmd,
            () => Task.FromResult(Result.Success(true)),
            CancellationToken.None
        );
        blockedResult.IsFailure.Should().BeTrue();
        blockedResult.Error.Code.Should().Be("Identity.SudoRequired");

        var (elevUser, elevEval, elevSudo) = CreateSecurityMocks(adminId, elevated: true);
        var allowedBehavior = new SovereignAccountSecurityBehavior<
            AssignPermissionsToRoleCommand,
            Result<bool>
        >(elevUser, elevEval, elevSudo);
        var allowedResult = await allowedBehavior.Handle(
            assignPermsCmd,
            () => Task.FromResult(Result.Success(true)),
            CancellationToken.None
        );
        allowedResult.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void UpdateTenantSettingsCommands_ShouldEnforceStrictStepUp_OnlyForSecurityPolicyMutations()
    {
        new UpdateCurrentTenantSettingsCommand(
            CompanyName: "Nile Sporting Club",
            PrimaryColor: "#C6FF00"
        )
            .EnforceStrictStepUp.Should()
            .BeFalse();
        new UpdateTenantSettingsCommand(
            TenantId: "enc-tenant",
            CompanyName: "Nile Sporting Club",
            LogoUrl: "https://cdn.scripe.org/logo.svg"
        )
            .EnforceStrictStepUp.Should()
            .BeFalse();

        new UpdateCurrentTenantSettingsCommand(Require2FA: false)
            .EnforceStrictStepUp.Should()
            .BeTrue();
        new UpdateCurrentTenantSettingsCommand(PasswordMinLength: 12)
            .EnforceStrictStepUp.Should()
            .BeTrue();
        new UpdateCurrentTenantSettingsCommand(IdentityProviderMode: "custom")
            .EnforceStrictStepUp.Should()
            .BeTrue();
        new UpdateTenantSettingsCommand("enc-tenant", AuditEnabled: false)
            .EnforceStrictStepUp.Should()
            .BeTrue();
        new UpdateTenantSettingsCommand("enc-tenant", CheckBreachedPasswords: false)
            .EnforceStrictStepUp.Should()
            .BeTrue();
        new UpdateTenantSettingsCommand(
            "enc-tenant",
            VenueOperatorScopeMode: VenueOperatorScopeMode.Restricted
        )
            .EnforceStrictStepUp.Should()
            .BeTrue();
        new UpdateCurrentTenantSecurityPolicyCommand(Require2FA: false)
            .EnforceStrictStepUp.Should()
            .BeTrue();
        new UpdateTenantSecurityPolicyCommand(
            Guid.NewGuid(),
            AuthenticationMode: TenantAuthenticationMode.Hybrid
        )
            .EnforceStrictStepUp.Should()
            .BeTrue();
    }

    [Fact]
    public async Task SovereignAccountSecurityEvaluator_ShouldFailClosedOnLoopbackAndUnparseableIps_WhenAllowlistConfigured()
    {
        var adminId = Guid.NewGuid();
        var repo = Substitute.For<ISovereignAccountRepository>();
        var evaluator = new SovereignAccountSecurityEvaluator(repo);

        repo.GetSecurityProfileReadOnlyAsync(adminId, Arg.Any<CancellationToken>())
            .Returns((AdminSecurityProfile?)null);
        (await evaluator.EvaluateIpAllowlistAsync(adminId, "127.0.0.1")).Allowed.Should().BeTrue();
        (await evaluator.EvaluateIpAllowlistAsync(adminId, null)).Allowed.Should().BeTrue();

        repo.GetSecurityProfileReadOnlyAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(
                new AdminSecurityProfile
                {
                    AdminId = adminId,
                    AllowedCidrsJson = "[\"10.24.0.0/16\"]",
                }
            );

        (await evaluator.EvaluateIpAllowlistAsync(adminId, "10.24.5.12")).Allowed.Should().BeTrue();
        (await evaluator.EvaluateIpAllowlistAsync(adminId, "127.0.0.1")).Allowed.Should().BeFalse();
        (await evaluator.EvaluateIpAllowlistAsync(adminId, "::1")).Allowed.Should().BeFalse();
        (await evaluator.EvaluateIpAllowlistAsync(adminId, "")).Allowed.Should().BeFalse();
        (await evaluator.EvaluateIpAllowlistAsync(adminId, "invalid-ip"))
            .Allowed.Should()
            .BeFalse();
        (await evaluator.EvaluateIpAllowlistAsync(adminId, null)).Allowed.Should().BeFalse();

        repo.GetSecurityProfileReadOnlyAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(
                new AdminSecurityProfile
                {
                    AdminId = adminId,
                    AllowedCidrsJson = "[\"127.0.0.1/32\"]",
                }
            );
        (await evaluator.EvaluateIpAllowlistAsync(adminId, "127.0.0.1")).Allowed.Should().BeTrue();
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

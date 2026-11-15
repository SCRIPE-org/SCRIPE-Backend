using Core.Application.Common;
using Core.Domain.Enums;
using Identity.Application.Behaviors;
using Identity.Application.Commands.Account;
using Identity.Application.DTOs.Account;
using Identity.Application.Queries.Account;
using Identity.Domain.Entities;
using NSubstitute;

namespace Identity.Application.Tests.Account;

/// <summary>
/// Unit tests covering IP CIDR allowlists, Sudo step-up behavior, Emergency Account Lockdown,
/// and Personal Access Token issuance.
/// </summary>
public sealed class SovereignAccountWorldTests
{
    private readonly SovereignAccountTestContext _ctx = new();

    /// <summary>
    /// Verifies CIDR IP allowlist evaluation across permitted and blocked client addresses.
    /// </summary>
    [Theory]
    [InlineData("10.24.5.12", "[\"10.24.0.0/16\"]", true)]
    [InlineData("192.168.1.50", "[\"10.24.0.0/16\"]", false)]
    [InlineData("203.0.113.9", "[\"0.0.0.0/0\"]", true)]
    public async Task EvaluateIpAllowlist_ShouldEnforceCidrBlocksCorrectly(
        string clientIp,
        string allowedCidrsJson,
        bool expectedAllowed
    )
    {
        var adminId = Guid.NewGuid();
        _ctx.SovereignRepo
            .GetSecurityProfileReadOnlyAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(
                new AdminSecurityProfile
                {
                    Id = Guid.NewGuid(),
                    AdminId = adminId,
                    AllowedCidrsJson = allowedCidrsJson,
                }
            );

        var evaluator = new SovereignAccountSecurityEvaluator(_ctx.SovereignRepo, _ctx.Cache);
        var (allowed, reason) = await evaluator.EvaluateIpAllowlistAsync(
            adminId,
            clientIp,
            CancellationToken.None
        );

        Assert.Equal(expectedAllowed, allowed);
        if (!expectedAllowed)
        {
            Assert.NotNull(reason);
            Assert.Contains(clientIp, reason);
        }
    }

    /// <summary>
    /// Verifies Sudo-protected commands are rejected prior to elevation and succeed afterward.
    /// </summary>
    [Fact]
    public async Task SovereignAccountSecurityBehavior_ShouldBlockSudoProtectedCommand_WhenNotElevated()
    {
        var adminId = Guid.NewGuid();
        _ctx.CurrentUser.Id.Returns(adminId);
        _ctx.CurrentUser.IpAddress.Returns("127.0.0.1");

        var evaluator = new SovereignAccountSecurityEvaluator(_ctx.SovereignRepo, _ctx.Cache);
        var behavior = new SovereignAccountSecurityBehavior<StrictSudoTestCommand, Result>(
            _ctx.CurrentUser,
            evaluator
        );

        var cmd = new StrictSudoTestCommand(StepUpToken: null);
        var blockedResult = await behavior.Handle(
            cmd,
            () => Task.FromResult(Result.Success()),
            CancellationToken.None
        );

        Assert.True(blockedResult.IsFailure);
        Assert.Equal("Identity.SudoRequired", blockedResult.Error.Code);

        evaluator.GrantSudoElevation(adminId);
        var allowedResult = await behavior.Handle(
            cmd,
            () => Task.FromResult(Result.Success()),
            CancellationToken.None
        );

        Assert.True(allowedResult.IsSuccess);
    }

    /// <summary>
    /// Verifies Emergency Account Lockdown requires exact confirmation and revokes all active sessions.
    /// </summary>
    [Fact]
    public async Task UpdateAccountSecurity_EmergencyLockdown_ShouldRequireMatchingConfirmationPhrase_AndRevokeAllSessions()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        _ctx.CurrentUser.Id.Returns(adminId);
        _ctx.CurrentUser.TenantId.Returns(tenantId);

        var admin = new Admin
        {
            Id = adminId,
            TenantId = tenantId,
            Username = "seif.enterprise",
            Email = "seif@scripe.org",
            PasswordHash = "hash",
        };
        _ctx.AdminRepo.GetByIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _ctx.SovereignRepo
            .GetOrCreateSecurityProfileAsync(
                adminId,
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new AdminSecurityProfile { Id = Guid.NewGuid(), AdminId = adminId });

        var evaluator = new SovereignAccountSecurityEvaluator(_ctx.SovereignRepo, _ctx.Cache);
        var handler = new UpdateAccountSecurityCommandHandler(
            _ctx.CurrentUser,
            _ctx.AdminRepo,
            _ctx.RefreshTokenRepo,
            _ctx.SovereignRepo,
            evaluator,
            _ctx.UnitOfWork,
            _ctx.AuditService,
            _ctx.Sender,
            _ctx.Localizer,
            _ctx.NotificationService
        );

        var badResult = await handler.Handle(
            new UpdateAccountSecurityCommand(
                new UpdateAccountSecurityRequest(
                    TriggerEmergencyLockdown: true,
                    LockdownConfirmationPhrase: "wrong-phrase"
                )
            ),
            CancellationToken.None
        );

        Assert.True(badResult.IsFailure);
        await _ctx.RefreshTokenRepo
            .DidNotReceive()
            .RevokeAllForAdminAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );

        _ctx.Sender
            .Send(Arg.Any<GetAccountSecurityQuery>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new AccountSecurityDto(
                        90,
                        true,
                        8,
                        DateTime.UtcNow,
                        false,
                        89,
                        [],
                        false,
                        null,
                        ["0.0.0.0/0"],
                        "127.0.0.1",
                        true
                    )
                )
            );

        var validResult = await handler.Handle(
            new UpdateAccountSecurityCommand(
                new UpdateAccountSecurityRequest(
                    TriggerEmergencyLockdown: true,
                    LockdownConfirmationPhrase: "LOCKDOWN"
                )
            ),
            CancellationToken.None
        );

        Assert.True(validResult.IsSuccess);
        await _ctx.RefreshTokenRepo
            .Received(1)
            .RevokeAllForAdminAsync(
                adminId,
                Arg.Is<string>(s => s.Contains("Emergency Account Lockdown")),
                Arg.Any<CancellationToken>()
            );
        await _ctx.NotificationService
            .Received(1)
            .SendAsync(
                Arg.Is<string>(s => s.Contains("Emergency Account Lockdown")),
                Arg.Any<string>(),
                NotificationType.Error,
                NotificationTarget.User,
                adminId,
                tenantId,
                NotificationCategory.Security,
                "/account/security",
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            );
    }

    /// <summary>
    /// Verifies Personal Access Token generation hashes secrets with SHA-256 and dispatches a security alert.
    /// </summary>
    [Fact]
    public async Task CreateAccountIntegrationItem_Pat_ShouldHashSecretWithSha256_AndTriggerSecurityNotification()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        _ctx.CurrentUser.Id.Returns(adminId);
        _ctx.CurrentUser.TenantId.Returns(tenantId);

        PersonalAccessToken? capturedPat = null;
        _ctx.SovereignRepo
            .AddPersonalAccessTokenAsync(
                Arg.Do<PersonalAccessToken>(p => capturedPat = p),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci => ci.Arg<PersonalAccessToken>());

        var handler = new CreateAccountIntegrationItemCommandHandler(
            _ctx.CurrentUser,
            _ctx.SovereignRepo,
            _ctx.UnitOfWork,
            _ctx.IdEncryption,
            _ctx.AuditService,
            _ctx.Localizer,
            _ctx.NotificationService
        );

        var cmd = new CreateAccountIntegrationItemCommand(
            new CreateAccountIntegrationItemRequest(
                ItemType: "PAT",
                Name: "Enterprise BI Sync CLI",
                Scopes: ["identity:read", "crm:read"],
                ExpiresInDays: 90
            )
        );

        var result = await handler.Handle(cmd, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.False(string.IsNullOrWhiteSpace(result.Value.OneTimePlaintextSecret));
        Assert.StartsWith("scr_pat_", result.Value.OneTimePlaintextSecret);
        Assert.NotNull(capturedPat);
        Assert.NotEqual(result.Value.OneTimePlaintextSecret, capturedPat!.TokenHash);
        Assert.Equal(
            SovereignAccountSecurityEvaluator.HashSha256(result.Value.OneTimePlaintextSecret!),
            capturedPat.TokenHash
        );

        await _ctx.NotificationService
            .Received(1)
            .SendAsync(
                Arg.Is<string>(t => t.Contains("Personal Access Token")),
                Arg.Any<string>(),
                NotificationType.Warning,
                NotificationTarget.User,
                adminId,
                Arg.Any<Guid?>(),
                NotificationCategory.Security,
                "/account/integrations",
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            );
    }
}

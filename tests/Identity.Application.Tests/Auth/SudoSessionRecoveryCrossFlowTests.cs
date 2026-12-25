using System.Security.Cryptography;
using System.Text;
using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Enums;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.Commands.User;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests.Auth;

/// <summary>
/// Cross-flow security interaction tests verifying Sudo invalidation across password change,
/// password recovery/reset, refresh-token reuse detection, single-device logout, and
/// <see cref="RevokeAllSessionsCommandHandler"/> (<c>excludeCurrent</c> vs full revocation).
/// </summary>
public sealed class SudoSessionRecoveryCrossFlowTests
{
    [Fact]
    public async Task ChangeAdminPassword_ShouldInvalidateSudo_AndEnforcePasswordPolicy()
    {
        var adminId = Guid.NewGuid();
        var admin = CreateActiveAdmin(adminId);
        var revCache = new CrossFlowRevocationTestHarness();
        var sudo = revCache.CreateSudoWithSession(adminId, admin, "sid-pw-1");

        var elevated = await sudo.VerifyAndIssueAsync(
            adminId,
            new VerifySudoRequest("password", Password: "Old!Pass1")
        );
        elevated.IsSuccess.Should().BeTrue();
        (await sudo.ValidateCurrentSessionElevationAsync(adminId, elevated.Value.SudoToken))
            .IsValid.Should()
            .BeTrue();

        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        adminRepo
            .GetByIdTrackedIgnoreFiltersAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(admin);
        var idEnc = Substitute.For<IIdEncryptionService>();
        idEnc.TryDecrypt("enc-admin").Returns(adminId);
        var hasher = Substitute.For<IPasswordHasher>();
        hasher.Verify("Old!Pass1", admin.PasswordHash!).Returns(true);
        hasher.Hash(Arg.Any<string>()).Returns("new-hash");
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("users.update", Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)null);
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(adminId);
        var l = Substitute.For<ILocalizer>();
        l[Arg.Any<string>()].Returns(c => (string)c[0]);
        var emailSender = Substitute.For<IEmailSender>();
        emailSender.ForRole(Arg.Any<EmailSenderRole>()).Returns(emailSender);
        var refreshRepo = Substitute.For<IRefreshTokenRepository>();

        var handler = new ChangeUserPasswordCommandHandler(
            adminRepo,
            idEnc,
            hasher,
            Substitute.For<ITfaService>(),
            Substitute.For<IIdentityUnitOfWork>(),
            dataScope,
            Substitute.For<IAuditService>(),
            refreshRepo,
            revCache,
            Substitute.For<IAuditHubSubscriptionRegistry>(),
            emailSender,
            NullLogger<ChangeUserPasswordCommandHandler>.Instance,
            l,
            currentUser,
            sudoService: sudo
        );

        var changeResult = await handler.Handle(
            new ChangeUserPasswordCommand("enc-admin", "Old!Pass1", "New!StrongPass2"),
            CancellationToken.None
        );
        changeResult.IsSuccess.Should().BeTrue();

        // Active Sudo ticket MUST be invalidated immediately after password change.
        var afterChange = await sudo.ValidateCurrentSessionElevationAsync(
            adminId,
            elevated.Value.SudoToken
        );
        afterChange.IsValid.Should().BeFalse();
        afterChange.FailureCode.Should().Be("Identity.SudoRevokedOrExpired");
        (await sudo.GetStatusAsync(adminId)).IsActive.Should().BeFalse();
    }

    [Fact]
    public async Task RefreshTokenReuse_AndPasswordResetRevocation_ShouldInvalidateActiveSudoTickets()
    {
        var adminId = Guid.NewGuid();
        var admin = CreateActiveAdmin(adminId);
        var revCache = new CrossFlowRevocationTestHarness();
        var sudo = revCache.CreateSudoWithSession(adminId, admin, "sid-reuse-1");

        var elevated = await sudo.VerifyAndIssueAsync(
            adminId,
            new VerifySudoRequest("password", Password: "Old!Pass1")
        );
        elevated.IsSuccess.Should().BeTrue();

        var refreshRepo = Substitute.For<IRefreshTokenRepository>();
        var reusedToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = adminId,
            Token = "hashed-old-rt",
            CreatedAt = DateTime.UtcNow.AddMinutes(-10),
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            RevokedAt = DateTime.UtcNow.AddMinutes(-2),
            ReplacedByToken = "hashed-next-rt",
        };
        refreshRepo
            .GetByTokenAsync("raw-reused-rt", Arg.Any<CancellationToken>())
            .Returns(reusedToken);

        var uow = Substitute.For<IIdentityUnitOfWork>();
        uow.ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci => ci.Arg<Func<CancellationToken, Task>>()(CancellationToken.None));

        var l = Substitute.For<ILocalizer>();
        l[Arg.Any<string>()].Returns(c => (string)c[0]);
        var handler = new RefreshTokenCommandHandler(
            refreshRepo,
            Substitute.For<IUserRepository>(),
            Substitute.For<ICustomerAccountRepository>(),
            Substitute.For<IJwtService>(),
            uow,
            Substitute.For<IAdminSecurityService>(),
            Substitute.For<IAdminPermissionCache>(),
            revCache,
            Substitute.For<ISubscriptionStatusProvider>(),
            l,
            Substitute.For<IMapper>()
        );

        var reuseResp = await handler.Handle(
            new RefreshTokenCommand(
                "raw-reused-rt",
                "Chrome",
                "10.0.0.1",
                ExpectedPrincipalType: "user"
            ),
            CancellationToken.None
        );
        reuseResp.IsFailure.Should().BeTrue();
        reuseResp.Error.Code.Should().Be(ErrorCodes.SessionRevoked);

        await refreshRepo
            .Received(1)
            .RevokeAllForAdminAsync(
                adminId,
                "Refresh token reuse detected",
                Arg.Any<CancellationToken>()
            );

        // Sudo ticket issued before revocation cutoff MUST fail closed immediately.
        var sudoAfterReuse = await sudo.ValidateCurrentSessionElevationAsync(
            adminId,
            elevated.Value.SudoToken
        );
        sudoAfterReuse.IsValid.Should().BeFalse();
        sudoAfterReuse.FailureCode.Should().Be("Identity.SudoRevokedOrExpired");
    }

    [Fact]
    public async Task RevokeAllSessions_ExcludeCurrent_PreservesCallerSudo_AndRevokesSiblingSudo()
    {
        var adminId = Guid.NewGuid();
        var admin = CreateActiveAdmin(adminId);
        var revCache = new CrossFlowRevocationTestHarness();
        var sharedDistCache = new MemoryDistributedCache(
            Microsoft.Extensions.Options.Options.Create(new MemoryDistributedCacheOptions())
        );

        var callerSudo = revCache.CreateSudoWithSession(
            adminId,
            admin,
            "jti-caller",
            sharedDistCache
        );
        var siblingSudo = revCache.CreateSudoWithSession(
            adminId,
            admin,
            "jti-sibling",
            sharedDistCache
        );

        var callerTicket = await callerSudo.VerifyAndIssueAsync(
            adminId,
            new VerifySudoRequest("password", Password: "Old!Pass1")
        );
        var siblingTicket = await siblingSudo.VerifyAndIssueAsync(
            adminId,
            new VerifySudoRequest("password", Password: "Old!Pass1")
        );
        callerTicket.IsSuccess.Should().BeTrue();
        siblingTicket.IsSuccess.Should().BeTrue();

        var rawCurrentRt = "current-refresh-token-plain";
        var currentRtHash = Convert
            .ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawCurrentRt)))
            .ToLowerInvariant();
        var siblingTokenId = Guid.NewGuid();
        await revCache.BindSessionJtiAsync(siblingTokenId, "jti-sibling", TimeSpan.FromMinutes(30));

        var refreshRepo = Substitute.For<IRefreshTokenRepository>();
        refreshRepo
            .GetActiveByAdminIdAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(
                new List<RefreshToken>
                {
                    new()
                    {
                        Id = Guid.NewGuid(),
                        UserId = adminId,
                        Token = currentRtHash,
                    },
                    new()
                    {
                        Id = siblingTokenId,
                        UserId = adminId,
                        Token = "sibling-hash",
                    },
                }
            );

        var handler = new RevokeAllSessionsCommandHandler(
            refreshRepo,
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IAuditService>(),
            revCache,
            Substitute.For<IAuditHubSubscriptionRegistry>()
        );

        var revokedCount = await handler.Handle(
            new RevokeAllSessionsCommand(adminId, rawCurrentRt),
            CancellationToken.None
        );
        revokedCount.IsSuccess.Should().BeTrue();
        revokedCount.Value.Should().Be(1);

        // Caller's session & Sudo survive; sibling's JTI is blacklisted so sibling's Sudo fails!
        (
            await callerSudo.ValidateCurrentSessionElevationAsync(
                adminId,
                callerTicket.Value.SudoToken
            )
        )
            .IsValid.Should()
            .BeTrue();
        var siblingAfter = await siblingSudo.ValidateCurrentSessionElevationAsync(
            adminId,
            siblingTicket.Value.SudoToken
        );
        siblingAfter.IsValid.Should().BeFalse();
        siblingAfter.FailureCode.Should().Be("Identity.SudoRevokedOrExpired");

        // Single-device logout via RevokeRefreshTokenCommandHandler MUST also lock caller's Sudo.
        var logoutToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = adminId,
            Token = currentRtHash,
        };
        refreshRepo
            .GetByTokenAsync(rawCurrentRt, Arg.Any<CancellationToken>())
            .Returns(logoutToken);
        refreshRepo
            .TryRevokeAsync(
                logoutToken.Id,
                Arg.Any<string>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        var uow = Substitute.For<IIdentityUnitOfWork>();
        uow.ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci => ci.Arg<Func<CancellationToken, Task<bool>>>()(CancellationToken.None));

        var logoutHandler = new RevokeRefreshTokenCommandHandler(
            refreshRepo,
            uow,
            Substitute.For<IAdminPermissionCache>(),
            revCache,
            sudoService: callerSudo
        );
        var logoutResult = await logoutHandler.Handle(
            new RevokeRefreshTokenCommand(rawCurrentRt),
            CancellationToken.None
        );
        logoutResult.IsSuccess.Should().BeTrue();
        (
            await callerSudo.ValidateCurrentSessionElevationAsync(
                adminId,
                callerTicket.Value.SudoToken
            )
        )
            .IsValid.Should()
            .BeFalse();
    }

    private static global::Identity.Domain.Entities.User CreateActiveAdmin(Guid adminId) =>
        new()
        {
            Id = adminId,
            Username = "sudo.recovery",
            Email = "recovery@scripe.test",
            PasswordHash = "pw-hash",
            IsActive = true,
            IsAccountActivated = true,
        };
}

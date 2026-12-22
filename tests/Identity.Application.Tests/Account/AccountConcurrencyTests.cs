using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Identity.Application.Abstractions;
using Identity.Application.Behaviors;
using Identity.Application.Commands.Account;
using Identity.Application.DTOs.Account;
using Identity.Application.DTOs.Auth;
using Identity.Application.Queries.Account;
using Identity.Domain.Entities;
using NSubstitute;

namespace Identity.Application.Tests.Account;

/// <summary>
/// Verifies optimistic concurrency enforcement (HTTP 409) across Account update commands and
/// database-level activity filtering before pagination.
/// </summary>
public sealed class AccountConcurrencyTests
{
    private readonly SovereignAccountTestContext _ctx = new();

    /// <summary>
    /// Verifies <see cref="UpdateAccountPreferencesCommandHandler"/> rejects stale RowVersion with HTTP 409 Conflict
    /// and advances RowVersion on valid concurrent-safe saves.
    /// </summary>
    [Fact]
    public async Task UpdateAccountPreferences_ShouldReturn409ConflictOnStaleRowVersion_AndAdvanceOnMatch()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        _ctx.CurrentUser.Id.Returns(adminId);
        _ctx.CurrentUser.TenantId.Returns(tenantId);

        var pref = new UserPreference
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            TenantId = tenantId,
            ThemeMode = "dark",
        };
        var initialVersion = pref.RowVersion!.ToArray();
        var staleVersion = new byte[] { 9, 8, 7, 6 };

        _ctx.SovereignRepo.GetOrCreatePreferenceAsync(
                adminId,
                tenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns(pref);
        _ctx.SovereignRepo.GetPreferenceReadOnlyAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(pref);
        _ctx.Sender.Send(Arg.Any<GetAccountPreferencesQuery>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
                new GetAccountPreferencesQueryHandler(
                    _ctx.CurrentUser,
                    _ctx.SovereignRepo,
                    _ctx.Localizer
                ).Handle(new GetAccountPreferencesQuery(), CancellationToken.None)
            );

        var handler = new UpdateAccountPreferencesCommandHandler(
            _ctx.CurrentUser,
            _ctx.SovereignRepo,
            _ctx.UnitOfWork,
            _ctx.Sender,
            _ctx.Localizer
        );

        var conflictResult = await handler.Handle(
            new UpdateAccountPreferencesCommand(
                new UpdateAccountPreferencesRequest(ThemeMode: "light")
                {
                    RowVersion = staleVersion,
                }
            ),
            CancellationToken.None
        );

        Assert.True(conflictResult.IsFailure);
        Assert.Equal(ErrorType.Conflict, conflictResult.Error.Type);
        Assert.Equal(ErrorCodes.ConcurrencyConflict, conflictResult.Error.Code);
        Assert.StartsWith("CONFLICT:", conflictResult.Error.Message);
        Assert.Equal("dark", pref.ThemeMode);
        await _ctx.UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());

        var okResult = await handler.Handle(
            new UpdateAccountPreferencesCommand(
                new UpdateAccountPreferencesRequest(ThemeMode: "light")
                {
                    RowVersion = initialVersion,
                }
            ),
            CancellationToken.None
        );

        Assert.True(okResult.IsSuccess);
        Assert.Equal("light", okResult.Value.ThemeMode);
        Assert.False(initialVersion.SequenceEqual(pref.RowVersion!));
        Assert.Equal(pref.RowVersion, okResult.Value.RowVersion);
        await _ctx.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Verifies <see cref="UpdateAccountSecurityCommandHandler"/> rejects stale RowVersion with HTTP 409 Conflict
    /// before executing Sudo elevation, lockdown, or CIDR changes.
    /// </summary>
    [Fact]
    public async Task UpdateAccountSecurity_ShouldReturn409ConflictOnStaleRowVersion_WithoutSideEffects()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        _ctx.CurrentUser.Id.Returns(adminId);
        _ctx.CurrentUser.TenantId.Returns(tenantId);

        var admin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            TenantId = tenantId,
            Username = "seif.enterprise",
            Email = "seif@scripe.org",
            PasswordHash = "hash",
        };
        var secProfile = new UserSecurityProfile
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            TenantId = tenantId,
        };
        var staleVersion = new byte[] { 1, 2, 3, 4 };

        _ctx.AdminRepo.GetByIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _ctx.SovereignRepo.GetOrCreateSecurityProfileAsync(
                adminId,
                tenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns(secProfile);

        var handler = new UpdateAccountSecurityCommandHandler(
            _ctx.CurrentUser,
            _ctx.AdminRepo,
            _ctx.RefreshTokenRepo,
            _ctx.SovereignRepo,
            _ctx.UnitOfWork,
            _ctx.AuditService,
            _ctx.Sender,
            _ctx.Localizer,
            _ctx.NotificationService
        );

        var conflictResult = await handler.Handle(
            new UpdateAccountSecurityCommand(
                new UpdateAccountSecurityRequest(
                    TriggerEmergencyLockdown: true,
                    LockdownConfirmationPhrase: "LOCKDOWN"
                )
                {
                    RowVersion = staleVersion,
                }
            ),
            CancellationToken.None
        );

        Assert.True(conflictResult.IsFailure);
        Assert.Equal(ErrorType.Conflict, conflictResult.Error.Type);
        Assert.Equal(ErrorCodes.ConcurrencyConflict, conflictResult.Error.Code);
        await _ctx
            .RefreshTokenRepo.DidNotReceive()
            .RevokeAllForAdminAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
        await _ctx.UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Verifies <see cref="UpdateAccountNotificationsCommandHandler"/> detects stale single-row and
    /// multi-row aggregate concurrency tokens and returns HTTP 409 Conflict.
    /// </summary>
    [Fact]
    public async Task UpdateAccountNotifications_ShouldReturn409Conflict_WhenMultiRowTokenIsStale()
    {
        var adminId = Guid.NewGuid();
        _ctx.CurrentUser.Id.Returns(adminId);

        var pref1 = new NotificationPreference
        {
            Id = Guid.NewGuid(),
            UserId = adminId,
            Category = NotificationCategory.Security,
            Channel = NotificationChannel.InApp,
            Enabled = true,
        };
        var pref2 = new NotificationPreference
        {
            Id = Guid.NewGuid(),
            UserId = adminId,
            Category = NotificationCategory.System,
            Channel = NotificationChannel.Email,
            Enabled = true,
        };

        var prefRepo = Substitute.For<INotificationPreferenceRepository>();
        var notifRepo = Substitute.For<INotificationRepository>();
        List<NotificationPreference> rows = [pref1, pref2];
        prefRepo.GetByUserIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(rows);
        notifRepo
            .GetByUserIdAsync(
                adminId,
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<bool?>(),
                Arg.Any<NotificationCategory?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((new List<UserNotification>(), 0));

        var getHandler = new GetAccountNotificationsQueryHandler(
            _ctx.CurrentUser,
            prefRepo,
            notifRepo,
            _ctx.IdEncryption,
            _ctx.Localizer
        );
        var snapshot = await getHandler.Handle(
            new GetAccountNotificationsQuery(),
            CancellationToken.None
        );
        Assert.True(snapshot.IsSuccess);
        Assert.NotNull(snapshot.Value.RowVersion);

        // Concurrent session advances pref2's version.
        pref2.AdvanceRowVersion();

        var updateHandler = new UpdateAccountNotificationsCommandHandler(
            _ctx.CurrentUser,
            prefRepo,
            _ctx.UnitOfWork,
            _ctx.Sender,
            _ctx.Localizer
        );

        var conflictResult = await updateHandler.Handle(
            new UpdateAccountNotificationsCommand(
                new UpdateAccountNotificationsRequest(QuietHoursEnabled: false)
                {
                    RowVersion = snapshot.Value.RowVersion,
                }
            ),
            CancellationToken.None
        );

        Assert.True(conflictResult.IsFailure);
        Assert.Equal(ErrorType.Conflict, conflictResult.Error.Type);
        Assert.Equal(ErrorCodes.ConcurrencyConflict, conflictResult.Error.Code);
        await _ctx.UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}

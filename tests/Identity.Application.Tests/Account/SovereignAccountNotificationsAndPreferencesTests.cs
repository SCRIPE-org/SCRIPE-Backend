using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Core.Infrastructure.Services;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Account;
using Identity.Application.DTOs.Account;
using Identity.Application.Queries.Account;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests.Account;

/// <summary>
/// Unit tests covering Account notifications, quiet hours, workstation preferences, and cache invalidation.
/// </summary>
public sealed class SovereignAccountNotificationsAndPreferencesTests
{
    private readonly SovereignAccountTestContext _ctx = new();

    /// <summary>
    /// Verifies overnight and daytime quiet-hour windows evaluate accurately.
    /// </summary>
    [Theory]
    [InlineData(22, 0, 7, 0, 23, 30, true)]
    [InlineData(22, 0, 7, 0, 3, 15, true)]
    [InlineData(22, 0, 7, 0, 12, 0, false)]
    [InlineData(13, 0, 15, 0, 14, 0, true)]
    [InlineData(13, 0, 15, 0, 16, 0, false)]
    public void NotificationService_IsWithinQuietHours_ShouldEvaluateOvernightAndDaytimeWindowsCorrectly(
        int startHour,
        int startMin,
        int endHour,
        int endMin,
        int nowHour,
        int nowMin,
        bool expectedQuiet
    )
    {
        var prefs = new List<NotificationPreference>
        {
            new()
            {
                UserId = Guid.NewGuid(),
                Channel = NotificationChannel.InApp,
                Category = NotificationCategory.General,
                Enabled = true,
                QuietHoursStart = new TimeSpan(startHour, startMin, 0),
                QuietHoursEnd = new TimeSpan(endHour, endMin, 0),
            },
        };

        var actual = NotificationService.IsWithinQuietHours(
            prefs,
            new TimeSpan(nowHour, nowMin, 0)
        );
        Assert.Equal(expectedQuiet, actual);
    }

    /// <summary>
    /// Verifies disabling quiet hours commits via <see cref="IIdentityUnitOfWork"/>
    /// rather than calling repository-level SaveChangesAsync, and verifies test alert dispatch.
    /// </summary>
    [Fact]
    public async Task UpdateAccountNotifications_ShouldClearQuietHoursViaUnitOfWork_AndDispatchTestAlert()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        _ctx.CurrentUser.Id.Returns(adminId);
        _ctx.CurrentUser.TenantId.Returns(tenantId);

        var prefRepo = Substitute.For<INotificationPreferenceRepository>();
        var notifRepo = Substitute.For<INotificationRepository>();

        var existingPref = new NotificationPreference
        {
            Id = Guid.NewGuid(),
            UserId = adminId,
            Channel = NotificationChannel.InApp,
            Category = NotificationCategory.Security,
            Enabled = true,
            QuietHoursStart = new TimeSpan(22, 0, 0),
            QuietHoursEnd = new TimeSpan(7, 0, 0),
        };
        prefRepo.GetByUserIdAsync(adminId, Arg.Any<CancellationToken>()).Returns([existingPref]);
        prefRepo.GetByIdAsync(existingPref.Id, Arg.Any<CancellationToken>()).Returns(existingPref);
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
        notifRepo.GetUnreadCountAsync(adminId, Arg.Any<CancellationToken>()).Returns(0);

        var queryHandler = new GetAccountNotificationsQueryHandler(
            _ctx.CurrentUser,
            prefRepo,
            notifRepo,
            _ctx.IdEncryption,
            _ctx.Localizer
        );
        _ctx.Sender.Send(Arg.Any<GetAccountNotificationsQuery>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
                queryHandler.Handle(ci.Arg<GetAccountNotificationsQuery>(), CancellationToken.None)
            );

        var updateHandler = new UpdateAccountNotificationsCommandHandler(
            _ctx.CurrentUser,
            prefRepo,
            _ctx.UnitOfWork,
            _ctx.Sender,
            _ctx.Localizer
        );

        var updateResult = await updateHandler.Handle(
            new UpdateAccountNotificationsCommand(
                new UpdateAccountNotificationsRequest(
                    CategoryRules:
                    [
                        new AccountNotificationCategoryRuleDto(
                            "Security",
                            "Security & Zero-Trust Alerts",
                            "Alerts",
                            InAppEnabled: true,
                            EmailEnabled: true,
                            SmsEnabled: false,
                            PushEnabled: true,
                            IsCriticalLocked: true
                        ),
                    ],
                    QuietHoursStart: "22:00",
                    QuietHoursEnd: "07:00",
                    QuietHoursEnabled: false
                )
            ),
            CancellationToken.None
        );

        Assert.True(updateResult.IsSuccess);
        Assert.Null(existingPref.QuietHoursStart);
        Assert.Null(existingPref.QuietHoursEnd);
        Assert.False(updateResult.Value.QuietHoursEnabled);
        await _ctx.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await prefRepo.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());

        var testHandler = new SendTestAccountNotificationCommandHandler(
            _ctx.CurrentUser,
            _ctx.NotificationService,
            _ctx.Sender,
            _ctx.Localizer
        );
        var testResult = await testHandler.Handle(
            new SendTestAccountNotificationCommand("Security"),
            CancellationToken.None
        );

        Assert.True(testResult.IsSuccess);
        await _ctx
            .NotificationService.Received(1)
            .SendAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                NotificationType.Info,
                NotificationTarget.User,
                adminId,
                tenantId,
                NotificationCategory.Security,
                "/account/notifications",
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            );
    }

    /// <summary>
    /// Verifies preference updates persist toast position with exactly one UoW commit across write+read.
    /// </summary>
    [Fact]
    public async Task UpdateAccountPreferences_ShouldPersistToastPosition_AndReturnUpdatedDto()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        _ctx.CurrentUser.Id.Returns(adminId);
        _ctx.CurrentUser.TenantId.Returns(tenantId);

        var pref = new AdminPreference
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            TenantId = tenantId,
            ToastPosition = "top-right",
            ThemeMode = "dark",
        };

        _ctx.SovereignRepo.GetOrCreatePreferenceAsync(
                adminId,
                tenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns(pref);
        _ctx.SovereignRepo.GetPreferenceReadOnlyAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(pref);

        var getHandler = new GetAccountPreferencesQueryHandler(
            _ctx.CurrentUser,
            _ctx.SovereignRepo,
            _ctx.Localizer
        );

        _ctx.Sender.Send(Arg.Any<GetAccountPreferencesQuery>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
                getHandler.Handle(ci.Arg<GetAccountPreferencesQuery>(), CancellationToken.None)
            );

        var updateHandler = new UpdateAccountPreferencesCommandHandler(
            _ctx.CurrentUser,
            _ctx.SovereignRepo,
            _ctx.UnitOfWork,
            _ctx.Sender,
            _ctx.Localizer
        );

        var result = await updateHandler.Handle(
            new UpdateAccountPreferencesCommand(
                new UpdateAccountPreferencesRequest(
                    ThemeMode: "light",
                    ToastPosition: "bottom-center"
                )
            ),
            CancellationToken.None
        );

        Assert.True(result.IsSuccess);
        Assert.Equal("bottom-center", result.Value.ToastPosition);
        Assert.Equal("light", result.Value.ThemeMode);
        Assert.Equal("bottom-center", pref.ToastPosition);
        Assert.Equal(pref.RowVersion, result.Value.RowVersion);
        await _ctx.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Verifies preference validator allows supported toast positions and rejects invalid values.
    /// </summary>
    [Theory]
    [InlineData("top-right", true)]
    [InlineData("top-left", true)]
    [InlineData("top-center", true)]
    [InlineData("bottom-right", true)]
    [InlineData("bottom-left", true)]
    [InlineData("bottom-center", true)]
    [InlineData("top-end", true)]
    [InlineData("top-start", true)]
    [InlineData("bottom-end", true)]
    [InlineData("bottom-start", true)]
    [InlineData("middle-screen", false)]
    [InlineData("invalid-corner", false)]
    public void UpdateAccountPreferencesCommandValidator_ShouldValidateToastPosition(
        string position,
        bool shouldBeValid
    )
    {
        var validator = new UpdateAccountPreferencesCommandValidator();
        var cmd = new UpdateAccountPreferencesCommand(
            new UpdateAccountPreferencesRequest(ToastPosition: position)
        );

        var result = validator.Validate(cmd);

        Assert.Equal(shouldBeValid, result.IsValid);
        if (!shouldBeValid)
            Assert.Contains(result.Errors, e => e.PropertyName.Contains("ToastPosition"));
    }

    /// <summary>
    /// Verifies all mutating Account commands implement <see cref="IInvalidatesCache"/> with non-empty prefixes.
    /// </summary>
    [Fact]
    public void AllAccountCommands_ShouldImplementIInvalidatesCache()
    {
        IInvalidatesCache[] commands =
        [
            new CreateAccountGovernanceActionCommand(
                new CreateAccountGovernanceActionRequest("DelegateAuthority")
            ),
            new RevokeAccountDelegationCommand("enc_1"),
            new CreateAccountIntegrationItemCommand(
                new CreateAccountIntegrationItemRequest("PAT", "CLI")
            ),
            new DeleteAccountIntegrationItemCommand("PAT", "enc_1"),
            new CreateAccountPlanActionCommand(
                new CreateAccountPlanActionRequest("RotateSupportPin")
            ),
            new SendTestAccountNotificationCommand("Security"),
            new UpdateAccountNotificationsCommand(new UpdateAccountNotificationsRequest()),
            new UpdateAccountPreferencesCommand(new UpdateAccountPreferencesRequest()),
            new PatchAccountRecordDisplayPreferencesCommand(
                new PatchAccountRecordDisplayPreferencesRequest(GlobalViewMode: "side_sheet")
            ),
            new UpdateAccountSecurityCommand(new UpdateAccountSecurityRequest()),
        ];

        Assert.All(commands, cmd =>
        {
            Assert.NotEmpty(cmd.CachePrefixesToInvalidate);
        });
    }
}

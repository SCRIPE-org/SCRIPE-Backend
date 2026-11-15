using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;
using Core.Application.Localization;
using Core.Domain.Enums;
using Identity.Application.Commands.Account;
using Identity.Application.DTOs.Account;

namespace Identity.Application.Queries.Account;

/// <summary>
/// Query handler for <see cref="GetAccountNotificationsQuery"/>.
/// Reads live <see cref="INotificationPreferenceRepository"/> rows and <see cref="INotificationRepository"/> feed.
/// </summary>
public sealed class GetAccountNotificationsQueryHandler
    : IRequestHandler<GetAccountNotificationsQuery, Result<AccountNotificationsDto>>
{
    private readonly ICurrentUser _currentUser;
    private readonly INotificationPreferenceRepository _prefRepository;
    private readonly INotificationRepository _notificationRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="GetAccountNotificationsQueryHandler"/>.
    /// </summary>
    public GetAccountNotificationsQueryHandler(
        ICurrentUser currentUser,
        INotificationPreferenceRepository prefRepository,
        INotificationRepository notificationRepository,
        IIdEncryptionService idEncryption,
        ILocalizer localizer
    )
    {
        _currentUser = currentUser;
        _prefRepository = prefRepository;
        _notificationRepository = notificationRepository;
        _idEncryption = idEncryption;
        _l = localizer;
    }

    /// <summary>
    /// Loads the notification channel matrix, quiet hours configuration, recent feed, and concurrency token.
    /// </summary>
    public async Task<Result<AccountNotificationsDto>> Handle(
        GetAccountNotificationsQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is not Guid adminId)
            return Error.Unauthorized(ErrorCodes.Unauthorized, _l["auth.notAuthenticated"]);

        var prefs = (await _prefRepository.GetByUserIdAsync(adminId, ct)) ?? [];
        var (rawRecentItems, _) = await _notificationRepository.GetByUserIdAsync(
            adminId,
            page: 1,
            pageSize: 15,
            isRead: null,
            category: null,
            ct: ct
        );
        var recentItems = rawRecentItems ?? [];
        var unreadCount = await _notificationRepository.GetUnreadCountAsync(adminId, ct);

        bool IsEnabled(NotificationCategory cat, NotificationChannel ch, bool defaultVal)
        {
            var match = prefs.FirstOrDefault(p => p.Category == cat && p.Channel == ch);
            return match?.Enabled ?? defaultVal;
        }

        var rules = new List<AccountNotificationCategoryRuleDto>
        {
            new(
                NotificationCategory.Security.ToString(),
                "Security & Zero-Trust Alerts",
                "Password rotations, WebAuthn Passkey enrollments, 2FA changes, PAT issuance, and suspicious sign-in attempts.",
                InAppEnabled: true,
                EmailEnabled: IsEnabled(
                    NotificationCategory.Security,
                    NotificationChannel.Email,
                    true
                ),
                SmsEnabled: IsEnabled(NotificationCategory.Security, NotificationChannel.SMS, true),
                PushEnabled: IsEnabled(
                    NotificationCategory.Security,
                    NotificationChannel.Push,
                    true
                ),
                IsCriticalLocked: true
            ),
            new(
                NotificationCategory.System.ToString(),
                "Platform & Tenant System Notices",
                "Subscription renewals, quota threshold warnings, schema migrations, and scheduled maintenance windows.",
                InAppEnabled: IsEnabled(
                    NotificationCategory.System,
                    NotificationChannel.InApp,
                    true
                ),
                EmailEnabled: IsEnabled(
                    NotificationCategory.System,
                    NotificationChannel.Email,
                    true
                ),
                SmsEnabled: IsEnabled(NotificationCategory.System, NotificationChannel.SMS, false),
                PushEnabled: IsEnabled(NotificationCategory.System, NotificationChannel.Push, true),
                IsCriticalLocked: false
            ),
            new(
                NotificationCategory.Activity.ToString(),
                "B2B Operational & Workflow Activity",
                "Role assignments, governance approvals, branch escalations, and cross-module operational updates.",
                InAppEnabled: IsEnabled(
                    NotificationCategory.Activity,
                    NotificationChannel.InApp,
                    true
                ),
                EmailEnabled: IsEnabled(
                    NotificationCategory.Activity,
                    NotificationChannel.Email,
                    false
                ),
                SmsEnabled: IsEnabled(
                    NotificationCategory.Activity,
                    NotificationChannel.SMS,
                    false
                ),
                PushEnabled: IsEnabled(
                    NotificationCategory.Activity,
                    NotificationChannel.Push,
                    true
                ),
                IsCriticalLocked: false
            ),
            new(
                NotificationCategory.General.ToString(),
                "General Announcements & Digests",
                "Release notes, executive digests, and non-urgent organizational broadcasts.",
                InAppEnabled: IsEnabled(
                    NotificationCategory.General,
                    NotificationChannel.InApp,
                    true
                ),
                EmailEnabled: IsEnabled(
                    NotificationCategory.General,
                    NotificationChannel.Email,
                    false
                ),
                SmsEnabled: IsEnabled(NotificationCategory.General, NotificationChannel.SMS, false),
                PushEnabled: IsEnabled(
                    NotificationCategory.General,
                    NotificationChannel.Push,
                    false
                ),
                IsCriticalLocked: false
            ),
        };

        var prefWithWindow = prefs.FirstOrDefault(p =>
            p.QuietHoursStart.HasValue && p.QuietHoursEnd.HasValue
        );
        var quietHoursEnabled = prefs.Count == 0 || prefWithWindow is not null;
        var quietStart = prefWithWindow?.QuietHoursStart is { } qs
            ? $"{qs.Hours:D2}:{qs.Minutes:D2}"
            : "23:00";
        var quietEnd = prefWithWindow?.QuietHoursEnd is { } qe
            ? $"{qe.Hours:D2}:{qe.Minutes:D2}"
            : "07:00";

        var feedDtos = recentItems
            .Select(n => new NotificationResponse(
                _idEncryption.Encrypt(n.Id),
                n.Title,
                n.Body,
                n.Type.ToString(),
                n.Category.ToString(),
                n.IsRead,
                n.ReadAt,
                n.ActionUrl,
                n.MetadataJson,
                n.CreatedAt
            ))
            .ToList();

        return new AccountNotificationsDto(
            rules,
            quietStart,
            quietEnd,
            SecurityAlertsBypassQuietHours: true,
            unreadCount,
            feedDtos,
            QuietHoursEnabled: quietHoursEnabled,
            RowVersion: AccountConcurrencyHelper.ComputeNotificationToken(prefs)
        );
    }
}

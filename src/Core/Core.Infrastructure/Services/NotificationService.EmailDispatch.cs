using System.Net;
using Core.Application.Abstractions;
using Core.Application.Emails;
using Core.Application.RowLevelSecurity;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Services;

/// <summary>
/// Email dispatch, quiet-hours evaluation, and unread-count queries for <see cref="NotificationService"/>.
/// </summary>
public sealed partial class NotificationService
{
    private async Task EnqueueEmailNotificationAsync(
        INotificationDbContext dbContext,
        Guid targetUserId,
        string title,
        string body,
        NotificationType type,
        NotificationCategory category,
        string? actionUrl,
        bool isCriticalSecurity,
        CancellationToken ct
    )
    {
        await TryEnqueueEmailNotificationAsync(
            dbContext,
            targetUserId,
            title,
            body,
            type,
            category,
            actionUrl,
            isCriticalSecurity,
            ct
        );
    }

    private async Task<(bool Succeeded, string? ErrorMessage)> TryEnqueueEmailNotificationAsync(
        INotificationDbContext dbContext,
        Guid targetUserId,
        string title,
        string body,
        NotificationType type,
        NotificationCategory category,
        string? actionUrl,
        bool isCriticalSecurity,
        CancellationToken ct
    )
    {
        try
        {
            var recipientEmail = await dbContext.GetRecipientEmailAsync(targetUserId, ct);
            if (string.IsNullOrWhiteSpace(recipientEmail))
                return (true, null);

            var badgeColor = isCriticalSecurity ? "#EF4444" : "#84CC16";
            var safeActionUrl = EmailSecurityPolicies.SafeActionUrl(actionUrl);
            var contentHtml = $"""
                <div style="margin-bottom: 16px;">
                    <span style="display:inline-block;padding:4px 10px;border-radius:4px;background:{badgeColor}20;color:{badgeColor};font-size:11px;font-weight:700;text-transform:uppercase;letter-spacing:0.06em;">
                        {WebUtility.HtmlEncode(category.ToString())} • {WebUtility.HtmlEncode(
                    type.ToString()
                )}
                    </span>
                </div>
                <p class="sx-text-body" style="font-size:15px;line-height:1.6;color:#1E293B;margin:0 0 18px 0;">
                    {WebUtility.HtmlEncode(body)}
                </p>
                {(
                    string.IsNullOrWhiteSpace(safeActionUrl)
                        ? ""
                        : $"""<p style="margin:20px 0 0 0;"><a href="{WebUtility.HtmlEncode(safeActionUrl)}" style="display:inline-block;padding:10px 18px;border-radius:6px;background:#84CC16;color:#0A0E17;font-weight:700;text-decoration:none;font-size:13px;">Open in SCRIPE Account Console</a></p>"""
                )}
                """;

            var htmlBody = ScripeEmailTheme.Page(
                title: WebUtility.HtmlEncode(title),
                tagline: isCriticalSecurity
                    ? "Critical Enterprise Account Security Telemetry"
                    : "SCRIPE Enterprise Notification Dispatch",
                contentHtml: contentHtml
            );

            await _emailQueue!.QueueEmailAsync(
                new EmailMessage(
                    To: recipientEmail,
                    Subject: EmailHeaderSanitizer.Sanitize($"[SCRIPE {category}] {title}"),
                    Body: htmlBody,
                    IsHtml: true,
                    SenderRole: isCriticalSecurity ? EmailSenderRole.Security : EmailSenderRole.Ops
                ),
                ct
            );

            return (true, null);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(
                ex,
                "Failed to enqueue email notification for user {UserId}",
                targetUserId
            );
            return (false, ex.Message);
        }
    }

    public static bool IsWithinQuietHours(
        IReadOnlyList<NotificationPreference> prefs,
        TimeSpan nowUtc
    )
    {
        var prefWithWindow = prefs.FirstOrDefault(p =>
            p.QuietHoursStart.HasValue && p.QuietHoursEnd.HasValue
        );
        if (
            prefWithWindow?.QuietHoursStart is not { } start
            || prefWithWindow.QuietHoursEnd is not { } end
        )
        {
            return false;
        }

        if (start == end)
        {
            return false;
        }

        return start < end ? nowUtc >= start && nowUtc < end : nowUtc >= start || nowUtc < end;
    }

    /// <inheritdoc />
    public Task<int> GetUnreadCountAsync(Guid userId, CancellationToken ct = default) =>
        GetUnreadCountAsync(userId, tenantId: null, ct);

    /// <inheritdoc />
    public async Task<int> GetUnreadCountAsync(
        Guid userId,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var rlsElevation = scope.ServiceProvider.GetService<IRlsElevationScope>();
        using var rlsScope = rlsElevation?.Begin(
            RlsElevationReason.IdentityResolution,
            "NotificationService.GetUnreadCount"
        )
            ?? RlsElevationScope.BeginAmbient(
                RlsElevationReason.IdentityResolution,
                "NotificationService.GetUnreadCount"
            );
        var dbContext = scope.ServiceProvider.GetRequiredService<INotificationDbContext>();
        return await dbContext
            .UserNotifications.IgnoreQueryFilters()
            .CountAsync(n => n.UserId == userId && !n.IsRead && n.TenantId == tenantId, ct);
    }
}

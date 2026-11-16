using Core.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Sovereign account notification preference and in-app alert development seeding.
/// </summary>
public partial class IdentityDevDataSeeder
{
    private static async Task SeedSovereignNotificationsAsync(
        IdentityDbContext context,
        Guid adminId,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        if (
            !await context
                .NotificationPreferences.IgnoreQueryFilters()
                .AnyAsync(p => p.UserId == adminId, ct)
        )
        {
            var quietStart = new TimeSpan(23, 0, 0);
            var quietEnd = new TimeSpan(7, 0, 0);
            var categories = new[]
            {
                NotificationCategory.Security,
                NotificationCategory.System,
                NotificationCategory.Activity,
                NotificationCategory.General,
            };
            foreach (var cat in categories)
            {
                await context.NotificationPreferences.AddRangeAsync(
                    new[]
                    {
                        new NotificationPreference
                        {
                            Id = Guid.NewGuid(),
                            UserId = adminId,
                            Category = cat,
                            Channel = NotificationChannel.InApp,
                            Enabled = true,
                            QuietHoursStart = quietStart,
                            QuietHoursEnd = quietEnd,
                        },
                        new NotificationPreference
                        {
                            Id = Guid.NewGuid(),
                            UserId = adminId,
                            Category = cat,
                            Channel = NotificationChannel.Email,
                            Enabled =
                                cat
                                    is NotificationCategory.Security
                                        or NotificationCategory.System,
                            QuietHoursStart = quietStart,
                            QuietHoursEnd = quietEnd,
                        },
                        new NotificationPreference
                        {
                            Id = Guid.NewGuid(),
                            UserId = adminId,
                            Category = cat,
                            Channel = NotificationChannel.SMS,
                            Enabled = cat == NotificationCategory.Security,
                            QuietHoursStart = quietStart,
                            QuietHoursEnd = quietEnd,
                        },
                        new NotificationPreference
                        {
                            Id = Guid.NewGuid(),
                            UserId = adminId,
                            Category = cat,
                            Channel = NotificationChannel.Push,
                            Enabled = cat != NotificationCategory.General,
                            QuietHoursStart = quietStart,
                            QuietHoursEnd = quietEnd,
                        },
                    },
                    ct
                );
            }
        }

        if (
            !await context
                .UserNotifications.IgnoreQueryFilters()
                .AnyAsync(n => n.UserId == adminId, ct)
        )
        {
            await context.UserNotifications.AddRangeAsync(
                new[]
                {
                    new UserNotification
                    {
                        Id = Guid.NewGuid(),
                        UserId = adminId,
                        TenantId = tenantId,
                        Title = "Zero-Trust Security Profile Initialized",
                        Body =
                            "Cryptographic Sudo protection, IP allowlist evaluation, and active session telemetry are configured for your administrator account.",
                        Type = NotificationType.Info,
                        Category = NotificationCategory.Security,
                        ActionUrl = "/account/security",
                        IsRead = false,
                        CreatedAt = DateTime.UtcNow.AddMinutes(-18),
                    },
                    new UserNotification
                    {
                        Id = Guid.NewGuid(),
                        UserId = adminId,
                        TenantId = tenantId,
                        Title = tenantId.HasValue
                            ? "Enterprise Edition Entitlements Active"
                            : "Platform Sovereign Control Plane Active",
                        Body = tenantId.HasValue
                            ? "Multi-branch B2B entitlements and quota monitors are synchronized for your organization."
                            : "Platform Sovereign boundaries, tenant oversight controls, and audit stream protections are synchronized.",
                        Type = NotificationType.Info,
                        Category = NotificationCategory.System,
                        ActionUrl = tenantId.HasValue ? "/account/plan" : "/account/security",
                        IsRead = true,
                        ReadAt = DateTime.UtcNow.AddHours(-2),
                        CreatedAt = DateTime.UtcNow.AddHours(-4),
                    },
                },
                ct
            );
        }
    }
}

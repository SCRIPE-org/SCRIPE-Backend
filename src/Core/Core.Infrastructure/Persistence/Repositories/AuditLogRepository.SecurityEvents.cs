using Core.Domain.Entities;
using Core.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;

namespace Core.Infrastructure.Persistence.Repositories;

/// <summary>
/// Security-event queries with database-level filtering and bounded pagination for <see cref="AuditLogRepository"/>.
/// </summary>
public sealed partial class AuditLogRepository
{
    /// <summary>
    /// Gets security-relevant audit log entries for a specific user/admin with database-level
    /// <paramref name="search"/> and <paramref name="category"/> filtering applied prior to pagination.
    /// </summary>
    public async Task<IReadOnlyList<AuditLog>> GetSecurityEventsForUserAsync(
        Guid userId,
        int page,
        int pageSize,
        string? search,
        string? category,
        CancellationToken ct = default
    )
    {
        var clampedPage = Math.Max(1, page);
        var clampedPageSize = Math.Clamp(pageSize, 1, 100);

        var securityEventTypes = new[]
        {
            AuditEventTypes.Login,
            AuditEventTypes.LoginFailed,
            AuditEventTypes.Logout,
            AuditEventTypes.PasswordChanged,
            AuditEventTypes.PasswordReset,
            AuditEventTypes.TwoFactorEnabled,
            AuditEventTypes.TwoFactorDisabled,
            AuditEventTypes.TwoFactorVerified,
            AuditEventTypes.BackupCodeUsed,
            AuditEventTypes.SessionRevoked,
            AuditEventTypes.AllSessionsRevoked,
            AuditEventTypes.ProfileUpdated,
            AuditEventTypes.BackupCodesRegenerated,
            AuditEventTypes.AccountLocked,
        };

        IQueryable<AuditLog> query = _context
            .AuditLogs.AsNoTracking()
            .Where(a => a.UserId == userId && securityEventTypes.Contains(a.EventType));

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(a =>
                a.EventType.ToLower().Contains(term)
                || (a.Endpoint != null && a.Endpoint.ToLower().Contains(term))
            );
        }

        if (
            !string.IsNullOrWhiteSpace(category)
            && !string.Equals(category.Trim(), "All", StringComparison.OrdinalIgnoreCase)
        )
        {
            var normalizedCategory = category.Trim();
            if (string.Equals(normalizedCategory, "Security", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(a =>
                    a.EventType.ToLower().Contains("login")
                    || a.EventType.ToLower().Contains("password")
                    || a.EventType.ToLower().Contains("twofactor")
                    || a.EventType.ToLower().Contains("passkey")
                    || a.EventType.ToLower().Contains("security")
                    || a.EventType.ToLower().Contains("lock")
                );
            }
            else if (
                string.Equals(normalizedCategory, "Mutation", StringComparison.OrdinalIgnoreCase)
            )
            {
                query = query.Where(a =>
                    !(
                        a.EventType.ToLower().Contains("login")
                        || a.EventType.ToLower().Contains("password")
                        || a.EventType.ToLower().Contains("twofactor")
                        || a.EventType.ToLower().Contains("passkey")
                        || a.EventType.ToLower().Contains("security")
                        || a.EventType.ToLower().Contains("lock")
                    )
                    && (
                        a.HttpMethod == "POST"
                        || a.HttpMethod == "PUT"
                        || a.HttpMethod == "PATCH"
                        || a.HttpMethod == "DELETE"
                    )
                );
            }
            else if (
                string.Equals(normalizedCategory, "Access", StringComparison.OrdinalIgnoreCase)
            )
            {
                query = query.Where(a =>
                    !(
                        a.EventType.ToLower().Contains("login")
                        || a.EventType.ToLower().Contains("password")
                        || a.EventType.ToLower().Contains("twofactor")
                        || a.EventType.ToLower().Contains("passkey")
                        || a.EventType.ToLower().Contains("security")
                        || a.EventType.ToLower().Contains("lock")
                    )
                    && a.HttpMethod != "POST"
                    && a.HttpMethod != "PUT"
                    && a.HttpMethod != "PATCH"
                    && a.HttpMethod != "DELETE"
                );
            }
            else
            {
                return Array.Empty<AuditLog>();
            }
        }

        return await query
            .OrderByDescending(a => a.Timestamp)
            .Skip((clampedPage - 1) * clampedPageSize)
            .Take(clampedPageSize)
            .ToListAsync(ct);
    }
}

using Core.Application.Common;
using Core.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Core.Infrastructure.Persistence.Repositories;

/// <summary>
/// Security-event queries with database-level filtering and bounded pagination for <see cref="AuditLogRepository"/>.
/// </summary>
public sealed partial class AuditLogRepository
{
    private static readonly string[] SecurityEventTypes =
    [
        AuditEventTypes.Login,
        AuditEventTypes.LoginFailed,
        AuditEventTypes.Logout,
        AuditEventTypes.PasswordChanged,
        AuditEventTypes.PasswordExpired,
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
        AuditEventTypes.PasskeyRegistered,
        AuditEventTypes.PasskeyRemoved,
        AuditEventTypes.BiometricSudoVerified,
        AuditEventTypes.PrivilegeEscalationAttempt,
    ];

    /// <summary>
    /// Gets security-relevant audit log entries for a specific principal with database-level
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
        var paged = await GetSecurityEventsForUserPagedAsync(
            userId,
            page,
            pageSize,
            search,
            category,
            fromUtc: null,
            toUtc: null,
            ct
        );
        return paged.Items;
    }

    /// <summary>
    /// Gets paginated security-relevant audit log entries for a specific principal with database-level
    /// search, category, and UTC date-range filtering plus total count.
    /// </summary>
    public Task<PagedResult<AuditLog>> GetSecurityEventsForUserPagedAsync(
        Guid userId,
        int page,
        int pageSize,
        string? search,
        string? category,
        DateTime? fromUtc,
        DateTime? toUtc,
        CancellationToken ct = default
    ) =>
        GetSecurityEventsForUserPagedAsync(
            userId,
            page,
            pageSize,
            search,
            category,
            fromUtc,
            toUtc,
            outcome: null,
            ct
        );

    /// <summary>
    /// Gets paginated security-relevant audit log entries for a specific principal with database-level
    /// search, category, outcome (<c>ALL</c>, <c>SUCCESS</c>, <c>FAILURE</c>), and UTC date-range filtering plus total count.
    /// </summary>
    public async Task<PagedResult<AuditLog>> GetSecurityEventsForUserPagedAsync(
        Guid userId,
        int page,
        int pageSize,
        string? search,
        string? category,
        DateTime? fromUtc,
        DateTime? toUtc,
        string? outcome,
        CancellationToken ct = default
    )
    {
        var clampedPage = Math.Max(1, page);
        var clampedPageSize = Math.Clamp(pageSize, 1, 100);

        if (
            !string.IsNullOrWhiteSpace(category)
            && !string.Equals(category.Trim(), "All", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(category.Trim(), "Security", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(category.Trim(), "Mutation", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(category.Trim(), "Access", StringComparison.OrdinalIgnoreCase)
        )
        {
            return PagedResult<AuditLog>.Empty(clampedPage, clampedPageSize);
        }

        if (
            !string.IsNullOrWhiteSpace(outcome)
            && !string.Equals(outcome.Trim(), "All", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(outcome.Trim(), "Success", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(outcome.Trim(), "Failure", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(outcome.Trim(), "Failed", StringComparison.OrdinalIgnoreCase)
        )
        {
            return PagedResult<AuditLog>.Empty(clampedPage, clampedPageSize);
        }

        IQueryable<AuditLog> query = BuildUserSecurityEventsQuery(
            userId,
            search,
            category,
            fromUtc,
            toUtc,
            outcome
        );

        var totalCount = await query.CountAsync(ct);
        var projected = await query
            .OrderByDescending(a => a.Timestamp)
            .Skip((clampedPage - 1) * clampedPageSize)
            .Take(clampedPageSize)
            .Select(a => new
            {
                a.Id,
                a.UserId,
                a.IsOperationalUser,
                a.EventType,
                a.HttpMethod,
                a.Endpoint,
                a.StatusCode,
                a.IsSuccess,
                a.IpAddress,
                a.UserAgent,
                a.CorrelationId,
                a.Timestamp,
                a.Metadata,
                a.NewValues,
            })
            .ToListAsync(ct);

        var items = projected
            .Select(x => new AuditLog
            {
                Id = x.Id,
                UserId = x.UserId,
                IsOperationalUser = x.IsOperationalUser,
                EventType = x.EventType,
                HttpMethod = x.HttpMethod,
                Endpoint = x.Endpoint,
                StatusCode = x.StatusCode,
                IsSuccess = x.IsSuccess,
                IpAddress = x.IpAddress,
                UserAgent = x.UserAgent,
                CorrelationId = x.CorrelationId,
                Timestamp = x.Timestamp,
                Metadata = x.Metadata,
                NewValues = x.NewValues,
            })
            .ToList();

        return new PagedResult<AuditLog>(items, totalCount, clampedPage, clampedPageSize);
    }
}

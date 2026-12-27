using Core.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Core.Infrastructure.Persistence.Repositories;

/// <summary>
/// Database-translatable query builder for user security-event audit filtering in
/// <see cref="AuditLogRepository"/>.
/// </summary>
public sealed partial class AuditLogRepository
{
    private IQueryable<AuditLog> BuildUserSecurityEventsQuery(
        Guid userId,
        string? search,
        string? category,
        DateTime? fromUtc,
        DateTime? toUtc,
        string? outcome
    )
    {
        IQueryable<AuditLog> query = _context
            .AuditLogs.AsNoTracking()
            .Where(a =>
                a.IsOperationalUser
                && a.UserId == userId
                && (SecurityEventTypes.Contains(a.EventType) || a.EventType.StartsWith("Account."))
            );

        if (fromUtc.HasValue)
        {
            var from = DateTime.SpecifyKind(fromUtc.Value, DateTimeKind.Utc);
            query = query.Where(a => a.Timestamp >= from);
        }

        if (toUtc.HasValue)
        {
            var to = DateTime.SpecifyKind(toUtc.Value, DateTimeKind.Utc);
            query = query.Where(a => a.Timestamp <= to);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(a =>
                a.EventType.ToLower().Contains(term)
                || (a.Endpoint != null && a.Endpoint.ToLower().Contains(term))
                || (a.CorrelationId != null && a.CorrelationId.ToLower().Contains(term))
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
                    || a.EventType.ToLower().Contains("sudo")
                    || a.EventType.ToLower().Contains("token")
                    || a.EventType.ToLower().Contains("delegation")
                    || a.EventType.ToLower().Contains("breakglass")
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
                        || a.EventType.ToLower().Contains("sudo")
                        || a.EventType.ToLower().Contains("token")
                        || a.EventType.ToLower().Contains("delegation")
                        || a.EventType.ToLower().Contains("breakglass")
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
                        || a.EventType.ToLower().Contains("sudo")
                        || a.EventType.ToLower().Contains("token")
                        || a.EventType.ToLower().Contains("delegation")
                        || a.EventType.ToLower().Contains("breakglass")
                    )
                    && a.HttpMethod != "POST"
                    && a.HttpMethod != "PUT"
                    && a.HttpMethod != "PATCH"
                    && a.HttpMethod != "DELETE"
                );
            }
        }

        if (
            !string.IsNullOrWhiteSpace(outcome)
            && !string.Equals(outcome.Trim(), "All", StringComparison.OrdinalIgnoreCase)
        )
        {
            var normalizedOutcome = outcome.Trim();
            if (string.Equals(normalizedOutcome, "Success", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(a =>
                    (a.StatusCode == null || a.StatusCode < 400)
                    && a.IsSuccess
                    && a.EventType != AuditEventTypes.LoginFailed
                    && a.EventType != AuditEventTypes.AccessDenied
                    && a.EventType != AuditEventTypes.AccountLocked
                    && a.EventType != AuditEventTypes.PrivilegeEscalationAttempt
                    && a.EventType != "Account.SudoVerificationFailed"
                    && a.EventType != "Account.SudoPolicyDowngradeRefused"
                    && a.EventType != "Account.SudoBruteForceLockout"
                );
            }
            else if (
                string.Equals(normalizedOutcome, "Failure", StringComparison.OrdinalIgnoreCase)
                || string.Equals(normalizedOutcome, "Failed", StringComparison.OrdinalIgnoreCase)
            )
            {
                query = query.Where(a =>
                    (a.StatusCode != null && a.StatusCode >= 400)
                    || !a.IsSuccess
                    || a.EventType == AuditEventTypes.LoginFailed
                    || a.EventType == AuditEventTypes.AccessDenied
                    || a.EventType == AuditEventTypes.AccountLocked
                    || a.EventType == AuditEventTypes.PrivilegeEscalationAttempt
                    || a.EventType == "Account.SudoVerificationFailed"
                    || a.EventType == "Account.SudoPolicyDowngradeRefused"
                    || a.EventType == "Account.SudoBruteForceLockout"
                );
            }
        }

        return query;
    }
}

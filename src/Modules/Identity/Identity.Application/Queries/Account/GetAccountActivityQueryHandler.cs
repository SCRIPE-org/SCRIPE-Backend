using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Identity.Application.Behaviors;
using Identity.Application.DTOs.Account;

namespace Identity.Application.Queries.Account;

/// <summary>
/// Query handler for <see cref="GetAccountActivityQuery"/>.
/// Queries immutable personal audit log records where UserId == CurrentUser.Id.
/// </summary>
public sealed class GetAccountActivityQueryHandler
    : IRequestHandler<GetAccountActivityQuery, Result<AccountActivityDto>>
{
    private readonly ICurrentUser _currentUser;
    private readonly IAuditLogRepository _auditLogRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="GetAccountActivityQueryHandler"/>.
    /// </summary>
    public GetAccountActivityQueryHandler(
        ICurrentUser currentUser,
        IAuditLogRepository auditLogRepository,
        IIdEncryptionService idEncryption,
        ILocalizer localizer
    )
    {
        _currentUser = currentUser;
        _auditLogRepository = auditLogRepository;
        _idEncryption = idEncryption;
        _l = localizer;
    }

    /// <summary>
    /// Retrieves personal audit log activity with database-level search, category, and UTC date-range
    /// filtering plus bounded pagination.
    /// </summary>
    public async Task<Result<AccountActivityDto>> Handle(
        GetAccountActivityQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is not Guid adminId)
            return Error.Unauthorized(ErrorCodes.Unauthorized, _l["auth.notAuthenticated"]);

        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);

        IReadOnlyList<AuditLog> items;
        int totalCount;

        var paged = string.IsNullOrWhiteSpace(request.Outcome)
            ? await _auditLogRepository.GetSecurityEventsForUserPagedAsync(
                adminId,
                page,
                pageSize,
                request.Search,
                request.Category,
                request.FromUtc,
                request.ToUtc,
                ct
            )
            : await _auditLogRepository.GetSecurityEventsForUserPagedAsync(
                adminId,
                page,
                pageSize,
                request.Search,
                request.Category,
                request.FromUtc,
                request.ToUtc,
                request.Outcome,
                ct
            );

        if (paged is not null)
        {
            items = paged.Items;
            totalCount = paged.TotalCount;
        }
        else
        {
            items =
                (
                    await _auditLogRepository.GetSecurityEventsForUserAsync(
                        adminId,
                        page: page,
                        pageSize: pageSize,
                        search: request.Search,
                        category: request.Category,
                        ct: ct
                    )
                ) ?? [];
            totalCount = items.Count;
        }

        var fromUtc = request.FromUtc.HasValue
            ? DateTime.SpecifyKind(request.FromUtc.Value, DateTimeKind.Utc)
            : (DateTime?)null;
        var toUtc = request.ToUtc.HasValue
            ? DateTime.SpecifyKind(request.ToUtc.Value, DateTimeKind.Utc)
            : (DateTime?)null;

        var dtos = new List<AccountAuditEntryDto>();
        var prevHash = "GENESIS-0000000000000000";

        foreach (var log in items)
        {
            if (fromUtc.HasValue && log.Timestamp < fromUtc.Value)
                continue;
            if (toUtc.HasValue && log.Timestamp > toUtc.Value)
                continue;

            if (
                !string.IsNullOrWhiteSpace(request.Search)
                && !log.EventType.Contains(request.Search, StringComparison.OrdinalIgnoreCase)
                && !(
                    log.Endpoint?.Contains(request.Search, StringComparison.OrdinalIgnoreCase)
                    ?? false
                )
                && !(
                    log.CorrelationId?.Contains(request.Search, StringComparison.OrdinalIgnoreCase)
                    ?? false
                )
            )
            {
                continue;
            }

            var category = ClassifyEventCategory(log.EventType, log.HttpMethod);
            if (
                !string.IsNullOrWhiteSpace(request.Category)
                && !string.Equals(request.Category, "All", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(category, request.Category, StringComparison.OrdinalIgnoreCase)
            )
            {
                continue;
            }

            var isFailure = IsFailureEvent(log);
            if (!MatchesOutcomeFilter(isFailure, request.Outcome))
            {
                continue;
            }

            var outcome = isFailure ? "Failed" : "Success";
            var chainInput = $"{prevHash}|{log.Id}|{log.EventType}|{log.Timestamp:O}";
            var chainHash = SovereignAccountSecurityEvaluator.HashSha256(chainInput);
            prevHash = chainHash;

            dtos.Add(
                new AccountAuditEntryDto(
                    _idEncryption.Encrypt(log.Id),
                    log.EventType,
                    category,
                    outcome,
                    log.Endpoint,
                    log.HttpMethod,
                    log.StatusCode ?? 200,
                    log.IpAddress,
                    log.UserAgent,
                    log.CorrelationId,
                    log.Timestamp,
                    $"SHA256:{chainHash[..16].ToUpperInvariant()}",
                    log.Metadata ?? log.NewValues
                )
            );
        }

        var secCount = dtos.Count(static x => x.Category == "Security");
        var mutCount = dtos.Count(static x => x.Category == "Mutation");
        var hasMore = (page * pageSize) < totalCount;

        return new AccountActivityDto(
            dtos.Count,
            secCount,
            mutCount,
            dtos,
            page,
            pageSize,
            totalCount,
            hasMore
        );
    }

    private static string ClassifyEventCategory(string eventType, string? httpMethod)
    {
        if (
            eventType.Contains("Login", StringComparison.OrdinalIgnoreCase)
            || eventType.Contains("Password", StringComparison.OrdinalIgnoreCase)
            || eventType.Contains("TwoFactor", StringComparison.OrdinalIgnoreCase)
            || eventType.Contains("Passkey", StringComparison.OrdinalIgnoreCase)
            || eventType.Contains("Security", StringComparison.OrdinalIgnoreCase)
            || eventType.Contains("Lock", StringComparison.OrdinalIgnoreCase)
            || eventType.Contains("Sudo", StringComparison.OrdinalIgnoreCase)
            || eventType.Contains("Token", StringComparison.OrdinalIgnoreCase)
            || eventType.Contains("Delegation", StringComparison.OrdinalIgnoreCase)
            || eventType.Contains("BreakGlass", StringComparison.OrdinalIgnoreCase)
        )
        {
            return "Security";
        }

        if (httpMethod is "POST" or "PUT" or "PATCH" or "DELETE")
            return "Mutation";

        return "Access";
    }

    private static bool IsFailureEvent(AuditLog log) =>
        (log.StatusCode is int code && code >= 400)
        || !log.IsSuccess
        || log.EventType
            is AuditEventTypes.LoginFailed
                or AuditEventTypes.AccessDenied
                or AuditEventTypes.AccountLocked
                or AuditEventTypes.PrivilegeEscalationAttempt
                or "Account.SudoVerificationFailed"
                or "Account.SudoPolicyDowngradeRefused"
                or "Account.SudoBruteForceLockout";

    private static bool MatchesOutcomeFilter(bool isFailure, string? outcomeFilter)
    {
        if (
            string.IsNullOrWhiteSpace(outcomeFilter)
            || string.Equals(outcomeFilter.Trim(), "All", StringComparison.OrdinalIgnoreCase)
        )
        {
            return true;
        }

        var normalized = outcomeFilter.Trim();
        if (string.Equals(normalized, "Success", StringComparison.OrdinalIgnoreCase))
            return !isFailure;

        if (
            string.Equals(normalized, "Failure", StringComparison.OrdinalIgnoreCase)
            || string.Equals(normalized, "Failed", StringComparison.OrdinalIgnoreCase)
        )
        {
            return isFailure;
        }

        return false;
    }
}

using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Behaviors;
using Identity.Application.DTOs.Account;
using Identity.Domain.Interfaces;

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
    /// Retrieves personal audit log activity with database-level search and category filtering prior to pagination.
    /// </summary>
    public async Task<Result<AccountActivityDto>> Handle(
        GetAccountActivityQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is not Guid adminId)
            return Error.Unauthorized(ErrorCodes.Unauthorized, _l["auth.notAuthenticated"]);

        var pageSize = Math.Clamp(request.PageSize, 1, 100);
        var items =
            (
                await _auditLogRepository.GetSecurityEventsForUserAsync(
                    adminId,
                    page: 1,
                    pageSize: pageSize,
                    search: request.Search,
                    category: request.Category,
                    ct: ct
                )
            ) ?? [];

        var dtos = new List<AccountAuditEntryDto>();
        var prevHash = "GENESIS-0000000000000000";

        foreach (var log in items)
        {
            if (
                !string.IsNullOrWhiteSpace(request.Search)
                && !log.EventType.Contains(request.Search, StringComparison.OrdinalIgnoreCase)
                && !(
                    log.Endpoint?.Contains(request.Search, StringComparison.OrdinalIgnoreCase)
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

            var outcome = (log.StatusCode ?? 200) < 400 ? "Success" : "Failed";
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
                    log.IpAddress ?? _currentUser.IpAddress ?? "127.0.0.1",
                    log.UserAgent ?? "SCRIPE Enterprise Web Portal",
                    log.CorrelationId ?? $"corr-{log.Id.ToString("N")[..10]}",
                    log.Timestamp,
                    $"SHA256:{chainHash[..16].ToUpperInvariant()}",
                    log.Metadata ?? log.NewValues
                )
            );
        }

        var secCount = dtos.Count(x => x.Category == "Security");
        var mutCount = dtos.Count(x => x.Category == "Mutation");

        return new AccountActivityDto(dtos.Count, secCount, mutCount, dtos);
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
        )
        {
            return "Security";
        }

        if (httpMethod is "POST" or "PUT" or "PATCH" or "DELETE")
            return "Mutation";

        return "Access";
    }
}

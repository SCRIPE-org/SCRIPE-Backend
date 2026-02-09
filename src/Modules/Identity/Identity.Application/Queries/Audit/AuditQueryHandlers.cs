using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;

namespace Identity.Application.Queries.Audit;

/// <summary>
/// Handler for GetAuditLogsQuery - returns paginated, filtered audit logs.
/// </summary>
public sealed class GetAuditLogsQueryHandler
    : IQueryHandler<GetAuditLogsQuery, PagedResult<AuditLogListResponse>>
{
    private readonly IAuditLogRepository _auditLogRepository;
    private readonly IDataScopeService _dataScopeService;

    public GetAuditLogsQueryHandler(
        IAuditLogRepository auditLogRepository,
        IDataScopeService dataScopeService
    )
    {
        _auditLogRepository = auditLogRepository;
        _dataScopeService = dataScopeService;
    }

    public async Task<Result<PagedResult<AuditLogListResponse>>> Handle(
        GetAuditLogsQuery request,
        CancellationToken ct
    )
    {
        var tenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("audit.view", ct);

        var filter = new AuditLogFilter
        {
            TenantIds = tenantIds,
            EventType = request.EventType,
            Username = request.Username,
            EntityType = request.EntityType,
            Search = request.Search,
            CorrelationId = request.CorrelationId,
            DateFrom = request.DateFrom,
            DateTo = request.DateTo,
            IsSuccess = request.IsSuccess,
        };

        var result = await _auditLogRepository.GetPagedAsync(
            filter,
            request.Page,
            request.PageSize,
            ct
        );

        var dtos = result
            .Items.Select(a => new AuditLogListResponse(
                a.Id,
                a.EventType,
                a.HttpMethod,
                a.Endpoint,
                a.EntityType,
                a.EntityId,
                a.Username,
                a.IsAdmin,
                a.IpAddress,
                a.IsSuccess,
                a.ErrorMessage,
                a.Timestamp,
                a.TenantId
            ))
            .ToList();

        return new PagedResult<AuditLogListResponse>(
            dtos,
            result.TotalCount,
            request.Page,
            request.PageSize
        );
    }
}

/// <summary>
/// Handler for GetAuditLogDetailQuery - returns full audit entry with old/new values.
/// </summary>
public sealed class GetAuditLogDetailQueryHandler
    : IQueryHandler<GetAuditLogDetailQuery, AuditLogDetailResponse>
{
    private readonly IAuditLogRepository _auditLogRepository;
    private readonly IDataScopeService _dataScopeService;
    private readonly ICurrentUser _currentUser;

    public GetAuditLogDetailQueryHandler(
        IAuditLogRepository auditLogRepository,
        IDataScopeService dataScopeService,
        ICurrentUser currentUser
    )
    {
        _auditLogRepository = auditLogRepository;
        _dataScopeService = dataScopeService;
        _currentUser = currentUser;
    }

    public async Task<Result<AuditLogDetailResponse>> Handle(
        GetAuditLogDetailQuery request,
        CancellationToken ct
    )
    {
        var entry = await _auditLogRepository.GetByIdAsync(request.Id, ct);
        if (entry == null)
            return Result.Failure<AuditLogDetailResponse>(
                new Error("AuditLog.NotFound", "Audit log entry not found.")
            );

        // Verify tenant scope: user can only view logs they have access to
        var tenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("audit.view", ct);
        if (
            tenantIds != null
            && entry.TenantId.HasValue
            && !tenantIds.Contains(entry.TenantId.Value)
        )
            return Result.Failure<AuditLogDetailResponse>(
                new Error(
                    "AuditLog.AccessDenied",
                    "You do not have access to this audit log entry."
                )
            );

        return new AuditLogDetailResponse(
            entry.Id,
            entry.EventType,
            entry.HttpMethod,
            entry.Endpoint,
            entry.EntityType,
            entry.EntityId,
            entry.OldValues,
            entry.NewValues,
            entry.ChangedProperties,
            entry.Username,
            entry.UserId,
            entry.IsAdmin,
            entry.IpAddress,
            entry.UserAgent,
            entry.CorrelationId,
            entry.StatusCode,
            entry.DurationMs,
            entry.IsSuccess,
            entry.ErrorMessage,
            entry.Timestamp,
            entry.Metadata,
            entry.TenantId
        );
    }
}

/// <summary>
/// Handler for ExportAuditLogsQuery - returns CSV bytes for file download.
/// </summary>
public sealed class ExportAuditLogsQueryHandler : IQueryHandler<ExportAuditLogsQuery, byte[]>
{
    private readonly IAuditLogRepository _auditLogRepository;
    private readonly IDataScopeService _dataScopeService;

    private const int MaxExportRows = 10_000;

    public ExportAuditLogsQueryHandler(
        IAuditLogRepository auditLogRepository,
        IDataScopeService dataScopeService
    )
    {
        _auditLogRepository = auditLogRepository;
        _dataScopeService = dataScopeService;
    }

    public async Task<Result<byte[]>> Handle(ExportAuditLogsQuery request, CancellationToken ct)
    {
        var tenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("audit.export", ct);

        var filter = new AuditLogFilter
        {
            TenantIds = tenantIds,
            EventType = request.EventType,
            Username = request.Username,
            EntityType = request.EntityType,
            Search = request.Search,
            CorrelationId = request.CorrelationId,
            DateFrom = request.DateFrom,
            DateTo = request.DateTo,
            IsSuccess = request.IsSuccess,
        };

        var result = await _auditLogRepository.GetPagedAsync(filter, 1, MaxExportRows, ct);

        // Build CSV
        using var ms = new MemoryStream();
        using var writer = new StreamWriter(ms, new System.Text.UTF8Encoding(true)); // BOM for Excel

        // Header row
        await writer.WriteLineAsync(
            "Id,EventType,HttpMethod,Endpoint,EntityType,EntityId,Username,IsAdmin,IpAddress,IsSuccess,ErrorMessage,Timestamp,TenantId"
        );

        // Data rows
        foreach (var a in result.Items)
        {
            await writer.WriteLineAsync(
                string.Join(
                    ",",
                    a.Id,
                    Escape(a.EventType),
                    Escape(a.HttpMethod),
                    Escape(a.Endpoint),
                    Escape(a.EntityType),
                    Escape(a.EntityId),
                    Escape(a.Username),
                    a.IsAdmin,
                    Escape(a.IpAddress),
                    a.IsSuccess,
                    Escape(a.ErrorMessage),
                    a.Timestamp.ToString("yyyy-MM-dd HH:mm:ss"),
                    a.TenantId?.ToString() ?? ""
                )
            );
        }

        await writer.FlushAsync();
        return ms.ToArray();
    }

    private static string Escape(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return "";
        // CSV escape: wrap in quotes if contains comma, quote, or newline
        if (value.Contains(',') || value.Contains('"') || value.Contains('\n'))
            return $"\"{value.Replace("\"", "\"\"")}\"";
        return value;
    }
}

using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Abstractions;
using Integrations.Application.DTOs;
using Integrations.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Integrations.Application.Queries;

/// <summary>
/// Represents the GetApiKeyActivityQuery type.
/// </summary>
public record GetApiKeyActivityQuery(
    string KeyId,
    Guid TenantId,
    int Page,
    int PageSize,
    string? EndpointFilter = null,
    string? MethodFilter = null,
    int? StatusCodeFilter = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    string? SortBy = null,
    bool SortDesc = true
) : IQuery<Result<PagedResult<ApiKeyActivityEntry>>>, IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Integrations.Enabled";
}

/// <summary>
/// Represents the GetApiKeyActivityQueryHandler type.
/// </summary>
public sealed class GetApiKeyActivityQueryHandler
    : IRequestHandler<GetApiKeyActivityQuery, Result<PagedResult<ApiKeyActivityEntry>>>
{
    private readonly IRepository<ApiKey, Guid> _keyRepo;
    private readonly IRepository<ApiKeyUsageLog, Guid> _logRepo;
    private readonly IIdEncryptionService _idEncryption;

    public GetApiKeyActivityQueryHandler(
        IRepository<ApiKey, Guid> keyRepo,
        IRepository<ApiKeyUsageLog, Guid> logRepo,
        IIdEncryptionService idEncryption
    )
    {
        _keyRepo = keyRepo;
        _logRepo = logRepo;
        _idEncryption = idEncryption;
    }

    public async Task<Result<PagedResult<ApiKeyActivityEntry>>> Handle(
        GetApiKeyActivityQuery request,
        CancellationToken ct
    )
    {
        var decryptedKeyId = _idEncryption.TryDecrypt(request.KeyId);
        if (decryptedKeyId is null || decryptedKeyId == Guid.Empty)
            return Result.Failure<PagedResult<ApiKeyActivityEntry>>(
                Error.NotFound("API key not found.")
            );
        var keyId = decryptedKeyId.Value;

        var key = await _keyRepo.GetByIdAsync(keyId, ct);
        if (key == null || key.TenantId != request.TenantId)
            return Result.Failure<PagedResult<ApiKeyActivityEntry>>(
                Error.NotFound("API key not found.")
            );

        var query = _logRepo.AsQueryable().Where(l => l.ApiKeyId == keyId).AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.EndpointFilter))
            query = query.Where(l => l.Endpoint.Contains(request.EndpointFilter));
        if (!string.IsNullOrWhiteSpace(request.MethodFilter))
            query = query.Where(l => l.Method == request.MethodFilter.ToUpper());
        if (request.StatusCodeFilter.HasValue)
            query = query.Where(l => l.StatusCode == request.StatusCodeFilter.Value);
        if (request.StartDate.HasValue)
            query = query.Where(l => l.RequestedAt >= request.StartDate.Value);
        if (request.EndDate.HasValue)
            query = query.Where(l => l.RequestedAt <= request.EndDate.Value);

        var totalCount = await query.CountAsync(ct);

        // Server-side sorting
        if (!string.IsNullOrWhiteSpace(request.SortBy))
        {
            var isDesc = request.SortDesc;
            query = request.SortBy.ToLower() switch
            {
                "endpoint" => isDesc
                    ? query.OrderByDescending(l => l.Endpoint)
                    : query.OrderBy(l => l.Endpoint),
                "method" => isDesc
                    ? query.OrderByDescending(l => l.Method)
                    : query.OrderBy(l => l.Method),
                "status" or "statuscode" => isDesc
                    ? query.OrderByDescending(l => l.StatusCode)
                    : query.OrderBy(l => l.StatusCode),
                "latency" or "responsetimems" => isDesc
                    ? query.OrderByDescending(l => l.ResponseTimeMs)
                    : query.OrderBy(l => l.ResponseTimeMs),
                "ipaddress" => isDesc
                    ? query.OrderByDescending(l => l.IpAddress)
                    : query.OrderBy(l => l.IpAddress),
                _ => isDesc
                    ? query.OrderByDescending(l => l.RequestedAt)
                    : query.OrderBy(l => l.RequestedAt),
            };
        }
        else
        {
            query = query.OrderByDescending(l => l.RequestedAt);
        }

        var dbItems = await query
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(ct);

        var items = dbItems
            .Select(l => new ApiKeyActivityEntry(
                _idEncryption.Encrypt(l.Id),
                l.Endpoint,
                l.Method,
                l.StatusCode,
                l.ResponseTimeMs,
                l.IpAddress,
                l.RequestedAt
            ))
            .ToList();

        var result = new PagedResult<ApiKeyActivityEntry>(
            items,
            totalCount,
            request.Page,
            request.PageSize
        );
        return Result<PagedResult<ApiKeyActivityEntry>>.Success(result);
    }
}

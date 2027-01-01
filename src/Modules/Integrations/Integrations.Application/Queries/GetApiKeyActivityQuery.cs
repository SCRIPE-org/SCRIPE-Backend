using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Abstractions;
using Integrations.Application.DTOs;
using Integrations.Domain.Entities;
using Integrations.Domain.Interfaces;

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
    public string RequiredFeatureName => "Integrations.ApiKeys.Enabled";
    public IReadOnlyList<string> RequiredFeatureNames =>
        ["Integrations.Enabled", "Integrations.ApiKeys.Enabled"];
}

/// <summary>
/// Represents the GetApiKeyActivityQueryHandler type.
/// </summary>
public sealed class GetApiKeyActivityQueryHandler
    : IRequestHandler<GetApiKeyActivityQuery, Result<PagedResult<ApiKeyActivityEntry>>>
{
    private readonly IRepository<ApiKey, Guid> _keyRepo;
    private readonly IApiKeyReadRepository _readRepo;
    private readonly IIdEncryptionService _idEncryption;

    public GetApiKeyActivityQueryHandler(
        IRepository<ApiKey, Guid> keyRepo,
        IApiKeyReadRepository readRepo,
        IIdEncryptionService idEncryption
    )
    {
        _keyRepo = keyRepo;
        _readRepo = readRepo;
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

        var (dbItems, totalCount) = await _readRepo.GetUsageLogsPagedAsync(
            keyId,
            request.EndpointFilter,
            request.MethodFilter,
            request.StatusCodeFilter,
            request.StartDate,
            request.EndDate,
            request.SortBy,
            request.SortDesc,
            request.Page,
            request.PageSize,
            ct
        );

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

using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.TenantFeatureDefinitions.GetTenantFeatureDefinitions;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.TenantFeatureDefinitions.GetTenantFeatureDefinitions;

/// <summary>
/// Executes read operations to resolve the <see cref="GetTenantFeatureDefinitions"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetTenantFeatureDefinitionsQueryHandler
    : IRequestHandler<
        GetTenantFeatureDefinitionsQuery,
        Result<PagedResult<TenantFeatureDefinitionListResponse>>
    >
{
    private readonly ITenantFeatureDefinitionRepository _repo;
    private readonly IIdEncryptionService _enc;

    public GetTenantFeatureDefinitionsQueryHandler(
        ITenantFeatureDefinitionRepository repo,
        IIdEncryptionService enc
    )
    {
        _repo = repo;
        _enc = enc;
    }

    public async Task<Result<PagedResult<TenantFeatureDefinitionListResponse>>> Handle(
        GetTenantFeatureDefinitionsQuery request,
        CancellationToken ct
    )
    {
        var decryptedTenantId = _enc.TryDecrypt(request.TenantId);
        if (decryptedTenantId is null || decryptedTenantId == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidId, "Invalid tenant ID.");
        var tenantId = decryptedTenantId.Value;
        var pageSize = Math.Min(request.PageSize, 100);

        var (items, total) = await _repo.GetPagedAsync(
            tenantId,
            request.Page,
            pageSize,
            request.Search,
            request.Category,
            ct
        );

        var dtos = items
            .Select(f => new TenantFeatureDefinitionListResponse(
                _enc.Encrypt(f.Id),
                f.Key,
                f.DisplayNameEn,
                f.DisplayNameAr,
                f.ValueType.ToString(),
                f.DefaultValue,
                f.Category,
                f.SortOrder,
                f.IsActive,
                f.PlanFeatures?.Count ?? 0,
                f.CreatedAt
            ))
            .ToList();

        return new PagedResult<TenantFeatureDefinitionListResponse>(
            dtos,
            total,
            request.Page,
            pageSize
        );
    }
}

using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries;


// â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
// GET TENANT FEATURE DEFINITIONS (PAGINATED)
// â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

public sealed class GetTenantFeatureDefinitionsQueryHandler
    : IQueryHandler<GetTenantFeatureDefinitionsQuery, PagedResult<TenantFeatureDefinitionListResponse>>
{
    private readonly ITenantFeatureDefinitionRepository _repo;
    private readonly IIdEncryptionService _enc;

    public GetTenantFeatureDefinitionsQueryHandler(
        ITenantFeatureDefinitionRepository repo,
        IIdEncryptionService enc)
    {
        _repo = repo;
        _enc = enc;
    }

    public async Task<Result<PagedResult<TenantFeatureDefinitionListResponse>>> Handle(
        GetTenantFeatureDefinitionsQuery request, CancellationToken ct)
    {
        var tenantId = _enc.Decrypt(request.TenantId);
        var pageSize = Math.Min(request.PageSize, 100);

        var (items, total) = await _repo.GetPagedAsync(
            tenantId, request.Page, pageSize, request.Search, request.Category, ct);

        var dtos = items.Select(f => new TenantFeatureDefinitionListResponse(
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
        )).ToList();

        return new PagedResult<TenantFeatureDefinitionListResponse>(dtos, total, request.Page, pageSize);
    }
}

using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries;

// ──────────────────────────────────────────────────────────────────
// GET TENANT FEATURE DEFINITIONS (PAGINATED)
// ──────────────────────────────────────────────────────────────────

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

// ──────────────────────────────────────────────────────────────────
// GET TENANT FEATURE DEFINITION BY ID
// ──────────────────────────────────────────────────────────────────

public sealed class GetTenantFeatureDefinitionByIdQueryHandler
    : IQueryHandler<GetTenantFeatureDefinitionByIdQuery, TenantFeatureDefinitionResponse>
{
    private readonly ITenantFeatureDefinitionRepository _repo;
    private readonly IIdEncryptionService _enc;
    private readonly ILocalizer _l;

    public GetTenantFeatureDefinitionByIdQueryHandler(
        ITenantFeatureDefinitionRepository repo,
        IIdEncryptionService enc,
        ILocalizer localizer)
    {
        _repo = repo;
        _enc = enc;
        _l = localizer;
    }

    public async Task<Result<TenantFeatureDefinitionResponse>> Handle(
        GetTenantFeatureDefinitionByIdQuery request, CancellationToken ct)
    {
        var id = _enc.Decrypt(request.Id);
        var tenantId = _enc.Decrypt(request.TenantId);

        var definition = await _repo.GetByIdAsync(id, ct);
        if (definition == null || definition.TenantId != tenantId)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("feature definition"));

        return new TenantFeatureDefinitionResponse(
            _enc.Encrypt(definition.Id),
            _enc.Encrypt(definition.TenantId),
            definition.Key,
            definition.DisplayNameEn,
            definition.DisplayNameAr,
            definition.ValueType.ToString(),
            definition.DefaultValue,
            definition.Category,
            definition.Description,
            definition.SortOrder,
            definition.IsActive,
            definition.PlanFeatures?.Count ?? 0,
            definition.CreatedAt,
            definition.ModifiedAt
        );
    }
}

// ──────────────────────────────────────────────────────────────────
// GET ACTIVE TENANT FEATURE DEFINITIONS (DROPDOWN)
// ──────────────────────────────────────────────────────────────────

public sealed class GetActiveTenantFeatureDefinitionsQueryHandler
    : IQueryHandler<GetActiveTenantFeatureDefinitionsQuery, IReadOnlyList<TenantFeatureDefinitionListResponse>>
{
    private readonly ITenantFeatureDefinitionRepository _repo;
    private readonly IIdEncryptionService _enc;

    public GetActiveTenantFeatureDefinitionsQueryHandler(
        ITenantFeatureDefinitionRepository repo,
        IIdEncryptionService enc)
    {
        _repo = repo;
        _enc = enc;
    }

    public async Task<Result<IReadOnlyList<TenantFeatureDefinitionListResponse>>> Handle(
        GetActiveTenantFeatureDefinitionsQuery request, CancellationToken ct)
    {
        var tenantId = _enc.Decrypt(request.TenantId);
        var items = await _repo.GetAllActiveAsync(tenantId, ct);

        IReadOnlyList<TenantFeatureDefinitionListResponse> dtos = items.Select(f => new TenantFeatureDefinitionListResponse(
            _enc.Encrypt(f.Id),
            f.Key,
            f.DisplayNameEn,
            f.DisplayNameAr,
            f.ValueType.ToString(),
            f.DefaultValue,
            f.Category,
            f.SortOrder,
            f.IsActive,
            0, // No plan count for dropdown — performance optimization
            f.CreatedAt
        )).ToList();

        return Result.Success<IReadOnlyList<TenantFeatureDefinitionListResponse>>(dtos);
    }
}

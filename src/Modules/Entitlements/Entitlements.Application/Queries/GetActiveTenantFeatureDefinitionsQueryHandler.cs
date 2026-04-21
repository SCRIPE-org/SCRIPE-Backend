using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries;


// â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
// GET ACTIVE TENANT FEATURE DEFINITIONS (DROPDOWN)
// â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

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
            0, // No plan count for dropdown â€” performance optimization
            f.CreatedAt
        )).ToList();

        return Result.Success<IReadOnlyList<TenantFeatureDefinitionListResponse>>(dtos);
    }
}

using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries;


// â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
// GET TENANT FEATURE DEFINITION BY ID
// â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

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

using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.TenantFeatureDefinitions.GetTenantFeatureDefinitionById;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.TenantFeatureDefinitions.GetTenantFeatureDefinitionById;

/// <summary>
/// Executes read operations to resolve the <see cref="GetTenantFeatureDefinitionById"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetTenantFeatureDefinitionByIdQueryHandler
    : IRequestHandler<GetTenantFeatureDefinitionByIdQuery, Result<TenantFeatureDefinitionResponse>>
{
    private readonly ITenantFeatureDefinitionRepository _repo;
    private readonly IIdEncryptionService _enc;
    private readonly ILocalizer _l;

    public GetTenantFeatureDefinitionByIdQueryHandler(
        ITenantFeatureDefinitionRepository repo,
        IIdEncryptionService enc,
        ILocalizer localizer
    )
    {
        _repo = repo;
        _enc = enc;
        _l = localizer;
    }

    public async Task<Result<TenantFeatureDefinitionResponse>> Handle(
        GetTenantFeatureDefinitionByIdQuery request,
        CancellationToken ct
    )
    {
        var decryptedId = _enc.TryDecrypt(request.Id);
        var decryptedTenantId = _enc.TryDecrypt(request.TenantId);
        if (
            decryptedId is null
            || decryptedId == Guid.Empty
            || decryptedTenantId is null
            || decryptedTenantId == Guid.Empty
        )
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid feature definition or tenant ID.");
        var id = decryptedId.Value;
        var tenantId = decryptedTenantId.Value;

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

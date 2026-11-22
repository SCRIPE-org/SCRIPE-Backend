using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.TenantFeatureDefinitions.GetActiveTenantFeatureDefinitions;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.TenantFeatureDefinitions.GetActiveTenantFeatureDefinitions;

/// <summary>
/// Executes read operations to resolve the <see cref="GetActiveTenantFeatureDefinitions"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetActiveTenantFeatureDefinitionsQueryHandler
    : IRequestHandler<
        GetActiveTenantFeatureDefinitionsQuery,
        Result<IReadOnlyList<TenantFeatureDefinitionListResponse>>
    >
{
    private readonly ITenantFeatureDefinitionRepository _repo;
    private readonly IIdEncryptionService _enc;

    public GetActiveTenantFeatureDefinitionsQueryHandler(
        ITenantFeatureDefinitionRepository repo,
        IIdEncryptionService enc
    )
    {
        _repo = repo;
        _enc = enc;
    }

    public async Task<Result<IReadOnlyList<TenantFeatureDefinitionListResponse>>> Handle(
        GetActiveTenantFeatureDefinitionsQuery request,
        CancellationToken ct
    )
    {
        var decryptedTenantId = _enc.TryDecrypt(request.TenantId);
        if (decryptedTenantId is null || decryptedTenantId == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidId, "Invalid tenant ID.");
        var tenantId = decryptedTenantId.Value;
        var items = await _repo.GetAllActiveAsync(tenantId, ct);

        IReadOnlyList<TenantFeatureDefinitionListResponse> dtos = items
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
                0, // No plan count for dropdown — performance optimization
                f.CreatedAt
            ))
            .ToList();

        return Result.Success<IReadOnlyList<TenantFeatureDefinitionListResponse>>(dtos);
    }
}

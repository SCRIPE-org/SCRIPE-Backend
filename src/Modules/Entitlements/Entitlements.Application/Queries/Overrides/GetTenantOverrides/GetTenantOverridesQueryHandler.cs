using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Overrides.GetTenantOverrides;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Overrides.GetTenantOverrides;

/// <summary>Handler for GetTenantOverridesQuery.</summary>
/// <summary>
/// Represents the GetTenantOverridesQueryHandler type.
/// </summary>
public sealed class GetTenantOverridesQueryHandler
    : IRequestHandler<GetTenantOverridesQuery, Result<List<FeatureOverrideResponse>>>
{
    private readonly IFeatureOverrideRepository _overrideRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;

    public GetTenantOverridesQueryHandler(
        IFeatureOverrideRepository overrideRepo,
        IIdEncryptionService idEncryption,
        IMapper mapper
    )
    {
        _overrideRepo = overrideRepo;
        _idEncryption = idEncryption;
        _mapper = mapper;
    }

    public async Task<Result<List<FeatureOverrideResponse>>> Handle(
        GetTenantOverridesQuery request,
        CancellationToken ct
    )
    {
        var decryptedTenantId = _idEncryption.TryDecrypt(request.TenantId);
        if (decryptedTenantId is null || decryptedTenantId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid tenant ID.");
        var tenantId = decryptedTenantId.Value;

        var overrides = await _overrideRepo.GetByTenantAsync(tenantId, ct);

        return _mapper.Map<List<FeatureOverrideResponse>>(overrides);
    }
}

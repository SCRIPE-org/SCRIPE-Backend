using Entitlements.Application.Queries.Overrides.GetTenantOverrides;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Overrides.GetTenantOverrides;

/// <summary>Handler for GetTenantOverridesQuery.</summary>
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
        var tenantId = _idEncryption.Decrypt(request.TenantId);
        if (tenantId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid tenant ID.");

        var overrides = await _overrideRepo.GetByTenantAsync(tenantId, ct);

        return _mapper.Map<List<FeatureOverrideResponse>>(overrides);
    }
}

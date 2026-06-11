using Entitlements.Application.Queries.Subscriptions.GetDowngradeImpact;
using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Subscriptions.GetDowngradeImpact;

/// <summary>Handler for GetDowngradeImpactQuery.</summary>
public sealed class GetDowngradeImpactQueryHandler
    : IRequestHandler<GetDowngradeImpactQuery, Result<DowngradeImpactReport>>
{
    private readonly IIdEncryptionService _idEncryption;
    private readonly IDowngradeImpactValidator _validator;

    public GetDowngradeImpactQueryHandler(
        IIdEncryptionService idEncryption,
        IDowngradeImpactValidator validator
    )
    {
        _idEncryption = idEncryption;
        _validator = validator;
    }

    public async Task<Result<DowngradeImpactReport>> Handle(
        GetDowngradeImpactQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _idEncryption.Decrypt(request.TenantId);
        var editionId = _idEncryption.Decrypt(request.TargetEditionId);

        if (tenantId == Guid.Empty || editionId == Guid.Empty)
            return Error.NotFound("ENTITY_INVALID_ID", "Invalid tenant or edition ID.");

        var report = await _validator.ValidateAsync(tenantId, editionId, ct);
        return report;
    }
}

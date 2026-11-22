using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Queries.Subscriptions.GetDowngradeImpact;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Subscriptions.GetDowngradeImpact;

/// <summary>Handler for GetDowngradeImpactQuery.</summary>
/// <summary>
/// Represents the GetDowngradeImpactQueryHandler type.
/// </summary>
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
        var decryptedTenantId = _idEncryption.TryDecrypt(request.TenantId);
        var decryptedEditionId = _idEncryption.TryDecrypt(request.TargetEditionId);

        if (
            decryptedTenantId is null
            || decryptedTenantId == Guid.Empty
            || decryptedEditionId is null
            || decryptedEditionId == Guid.Empty
        )
            return Error.NotFound("ENTITY_INVALID_ID", "Invalid tenant or edition ID.");

        var tenantId = decryptedTenantId.Value;

        var editionId = decryptedEditionId.Value;

        var report = await _validator.ValidateAsync(tenantId, editionId, ct);
        return report;
    }
}

using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Infrastructure.Services;

/// <summary>Reads OrganizationCore legal entities without exposing cross-tenant records.</summary>
public sealed class LegalEntityReader(ILegalEntityRepository repository) : ILegalEntityReader
{
    public async Task<Result<LegalEntitySummary>> GetByIdAsync(
        Guid tenantId, Guid legalEntityId, CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty || legalEntityId == Guid.Empty)
            return Error.NotFound(ErrorCodes.NotFound, "The referenced legal entity was not found.");

        var entity = await repository.GetByIdAsync(legalEntityId, ct);
        if (entity is null || entity.IsDeleted || entity.TenantId != tenantId)
            return Error.NotFound(ErrorCodes.NotFound, "The referenced legal entity was not found.");

        return new LegalEntitySummary(entity.Id, tenantId, entity.Name, entity.IsActive);
    }
}

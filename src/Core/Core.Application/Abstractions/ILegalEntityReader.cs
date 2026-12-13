using Core.Application.Common;

namespace Core.Application.Abstractions;

/// <summary>Resolves a legal entity inside the requested tenant.</summary>
public interface ILegalEntityReader
{
    Task<Result<LegalEntitySummary>> GetByIdAsync(
        Guid tenantId, Guid legalEntityId, CancellationToken ct = default
    );
}

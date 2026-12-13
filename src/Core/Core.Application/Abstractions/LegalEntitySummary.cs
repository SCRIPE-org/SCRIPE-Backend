namespace Core.Application.Abstractions;

/// <summary>Tenant-scoped legal entity metadata for cross-module validation.</summary>
public sealed record LegalEntitySummary(Guid Id, Guid TenantId, string Name, bool IsActive);

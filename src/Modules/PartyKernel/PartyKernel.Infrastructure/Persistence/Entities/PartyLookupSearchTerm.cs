using PartyKernel.Domain.Enums;

namespace PartyKernel.Infrastructure.Persistence.Entities;

/// <summary>
/// PartyKernel-owned, tenant-scoped n-gram used only to retrieve a bounded name-search candidate
/// set. It stores normalized fragments, never canonical names or contact values.
/// </summary>
public sealed class PartyLookupSearchTerm
{
    public Guid PartyId { get; set; }
    public Guid? TenantId { get; set; }
    public PartyType PartyType { get; set; }
    public string FieldKey { get; set; } = string.Empty;
    public int ProfileVersion { get; set; }
    public string Term { get; set; } = string.Empty;
}

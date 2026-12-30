using Contacts.Domain.Enums;

namespace Contacts.Infrastructure.Persistence.Entities;

/// <summary>
/// Contacts-owned, tenant-scoped n-gram used only to retrieve a bounded name-search candidate
/// set. It stores normalized fragments, never canonical names or contact values.
/// </summary>
public sealed class ContactLookupSearchTerm
{
    public Guid ContactId { get; set; }
    public Guid? TenantId { get; set; }
    public ContactType ContactType { get; set; }
    public string FieldKey { get; set; } = string.Empty;
    public int ProfileVersion { get; set; }
    public string Term { get; set; } = string.Empty;
}

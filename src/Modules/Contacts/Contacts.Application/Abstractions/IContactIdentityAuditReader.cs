using Contacts.Application.DTOs;

namespace Contacts.Application.Abstractions;

/// <summary>Reads tenant-scoped Contact/profile integrity counts without modifying data.</summary>
public interface IContactIdentityAuditReader
{
    Task<ContactIdentityAuditResponse> GetForTenantAsync(
        Guid tenantId,
        CancellationToken ct = default
    );
}

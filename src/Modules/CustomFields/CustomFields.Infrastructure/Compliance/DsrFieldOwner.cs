using Core.Application.Abstractions.Compliance;
using CustomFields.Domain.Entities;
using CustomFields.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CustomFields.Infrastructure.Compliance;

/// <summary>
/// DSR jobs run without ambient tenant filters. A GUID identifies a record only within its
/// registered entity type. Exports and erasures must use the same owner boundary in both stores.
/// </summary>
internal sealed class DsrFieldOwner
{
    public DsrFieldOwner(
        CustomFieldsDbContext context,
        Guid subjectId,
        SubjectType subjectType,
        Guid? tenantId
    )
    {
        EntityTypeKey = subjectType switch
        {
            SubjectType.User => "identity.user",
            SubjectType.CustomerAccount => "identity.customer-account",
            _ => throw new ArgumentOutOfRangeException(nameof(subjectType)),
        };

        Values = context
            .EntityFieldValues.IgnoreQueryFilters()
            .Where(v =>
                v.EntityTypeKey == EntityTypeKey
                && v.OwnerEntityId == subjectId
                && (!tenantId.HasValue || v.TenantId == tenantId.Value)
            );
        LegacyValues = context
            .CustomFieldValues.IgnoreQueryFilters()
            .Where(v =>
                v.EntityTypeKey == EntityTypeKey
                && v.OwnerEntityId == subjectId
                && (!tenantId.HasValue || v.TenantId == tenantId.Value)
            );
    }

    public string EntityTypeKey { get; }
    public IQueryable<EntityFieldValue> Values { get; }
    public IQueryable<CustomFieldValue> LegacyValues { get; }
}

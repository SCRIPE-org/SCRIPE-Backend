using CustomFields.Domain.Entities;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Services;

/// <summary>
/// Default <see cref="IFieldUsageProbe"/> — see that interface for why this is shared rather than
/// inlined into the two handlers that need it.
///
/// <para>
/// One id serves both tables: <c>FieldDefinition.Id</c> IS <c>CustomField.Id</c> verbatim by Wave
/// 1's dual-write ruling, so <c>EntityFieldValue.FieldDefinitionId</c> and
/// <c>CustomFieldValue.CustomFieldId</c> both match <c>field.Id</c> with no lookup in between.
/// </para>
/// </summary>
public sealed class FieldUsageProbe : IFieldUsageProbe
{
    private readonly IEntityFieldValueRepository _values;
    private readonly ICustomFieldValueRepository _legacyValues;

    public FieldUsageProbe(
        IEntityFieldValueRepository values,
        ICustomFieldValueRepository legacyValues
    )
    {
        _values = values;
        _legacyValues = legacyValues;
    }

    public async Task<FieldUsageSnapshot> ProbeCallerScopedAsync(
        CustomField field,
        CancellationToken ct = default
    )
    {
        var byEntityType = await _values.CountByEntityTypeForDefinitionAsync(field.Id, ct);
        var legacy = await _legacyValues.CountForFieldAsync(field.Id, ct);

        return new FieldUsageSnapshot(
            TotalValueCount: byEntityType.Sum(r => r.Count),
            ByEntityType: byEntityType,
            LegacyValueCount: legacy,
            IsPlatformOwned: field.TenantId is null,
            IsPlatformWideScope: false,
            // Left null rather than set to 1. A caller-scoped probe cannot know how many tenants
            // hold values, and reporting "1" would be a measurement this method never took.
            AffectedTenantCount: null
        );
    }

    public async Task<FieldUsageSnapshot> ProbePlatformWideAsync(
        CustomField field,
        CancellationToken ct = default
    )
    {
        var byEntityType = await _values.CountByEntityTypeForDefinitionIgnoringTenantAsync(
            field.Id,
            ct
        );
        var legacy = await _legacyValues.CountForFieldIgnoringTenantAsync(field.Id, ct);
        var tenants = await _values.CountDistinctTenantsForDefinitionIgnoringTenantAsync(
            field.Id,
            ct
        );

        return new FieldUsageSnapshot(
            TotalValueCount: byEntityType.Sum(r => r.Count),
            ByEntityType: byEntityType,
            LegacyValueCount: legacy,
            IsPlatformOwned: field.TenantId is null,
            IsPlatformWideScope: true,
            AffectedTenantCount: tenants
        );
    }
}

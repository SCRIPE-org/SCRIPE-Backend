using Core.Domain.RowLevelSecurity;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Core.Infrastructure.RowLevelSecurity;

/// <summary>
/// Resolved physical table and column metadata for an EF-mapped entity, extracted strictly from the
/// compiled provider EF Core <see cref="IModel"/> via <see cref="StoreObjectIdentifier.Table(string, string?)"/>.
/// </summary>
public sealed record ResolvedRlsTableSpec(
    RlsEntityPolicySpec Spec,
    string ModuleName,
    string Schema,
    string TableName,
    string? TenantColumnName,
    bool IsTenantColumnNullable,
    string? GlobalFlagColumnName,
    string? ParentSchema,
    string? ParentTableName,
    string? FkColumnName,
    string? ParentKeyColumnName,
    IReadOnlyList<ResolvedRlsParentHop> ParentChain,
    ResolvedRlsParentHop? SecondaryParentHop,
    string? PublicReadColumnName = null,
    string? PublicReadColumnStoreType = null,
    string? PrimaryKeyColumnName = null,
    string? PrimaryKeyColumnStoreType = null
)
{
    /// <summary>
    /// Gets a value indicating whether this table requires database-level RLS policies.
    /// </summary>
    public bool RequiresRlsPolicy => Spec.Tier != RlsTableTier.PlatformGlobal;
}

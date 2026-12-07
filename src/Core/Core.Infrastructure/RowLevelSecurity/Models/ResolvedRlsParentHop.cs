using Core.Domain.RowLevelSecurity;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Core.Infrastructure.RowLevelSecurity;

/// <summary>
/// Resolved physical database metadata for a single parent-join hop extracted directly from a compiled EF Core <see cref="IModel"/>.
/// </summary>
public sealed record ResolvedRlsParentHop(
    string ParentEntityClrName,
    string ParentSchema,
    string ParentTableName,
    string FkColumnName,
    string ParentKeyColumnName,
    string? ParentTenantColumnName,
    bool ParentTenantColumnNullable,
    RlsTableTier ParentTier,
    bool ParentAllowSovereignHomeTenant,
    string? ParentGlobalFlagColumnName,
    string? FkColumnStoreType = null,
    bool IsFkColumnNullable = false,
    string? ParentPublicReadColumnName = null,
    int? ParentPublicReadIntValue = null
);

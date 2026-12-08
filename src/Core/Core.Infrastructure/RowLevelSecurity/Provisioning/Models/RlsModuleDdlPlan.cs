using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Database;

namespace Core.Infrastructure.RowLevelSecurity.Provisioning;

/// <summary>
/// Complete ordered DDL plan for a single SCRIPE module DbContext.
/// </summary>
/// <param name="ModuleName">Canonical module name (for example, <c>Core</c>, <c>Identity</c>, <c>CRM</c>).</param>
/// <param name="Provider">Target database provider.</param>
/// <param name="Mode">Target enforcement mode (<see cref="RlsEnforcementMode.Off"/>, <see cref="RlsEnforcementMode.Audit"/>, or <see cref="RlsEnforcementMode.Enforce"/>).</param>
/// <param name="Schema">Default schema for the module.</param>
/// <param name="ResolvedTables">All tables resolved from the compiled EF Core <see cref="Microsoft.EntityFrameworkCore.Metadata.IModel"/>.</param>
/// <param name="Statements">Ordered idempotent DDL statements to execute.</param>
public sealed record RlsModuleDdlPlan(
    string ModuleName,
    DatabaseProvider Provider,
    RlsEnforcementMode Mode,
    string Schema,
    IReadOnlyList<ResolvedRlsTableSpec> ResolvedTables,
    IReadOnlyList<RlsDdlStatement> Statements
)
{
    /// <summary>
    /// Gets the number of tables requiring RLS policies (all tiers except <see cref="RlsTableTier.PlatformGlobal"/>).
    /// </summary>
    public int ProtectedTableCount => ResolvedTables.Count(t => t.RequiresRlsPolicy);

    /// <summary>
    /// Gets the number of explicitly exempt global tables (<see cref="RlsTableTier.PlatformGlobal"/>).
    /// </summary>
    public int GlobalExemptTableCount => ResolvedTables.Count(t => !t.RequiresRlsPolicy);
}

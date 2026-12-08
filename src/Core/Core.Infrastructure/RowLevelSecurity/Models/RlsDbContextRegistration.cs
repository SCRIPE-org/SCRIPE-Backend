namespace Core.Infrastructure.RowLevelSecurity;

/// <summary>
/// Marker registration linking a logical module name to its base EF Core <see cref="Microsoft.EntityFrameworkCore.DbContext"/> type
/// for Row-Level Security (RLS) policy provisioning and live verification.
/// </summary>
/// <param name="ModuleName">Canonical module name (for example, <c>Core</c>, <c>Identity</c>, <c>CRM</c>).</param>
/// <param name="ContextType">The module's base <see cref="Microsoft.EntityFrameworkCore.DbContext"/> CLR type.</param>
public sealed record RlsDbContextRegistration(string ModuleName, Type ContextType);

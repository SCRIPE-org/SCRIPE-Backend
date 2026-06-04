using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace Marketplace.Infrastructure.Persistence;

/// <summary>
/// SQL Server–specific DbContext for the Marketplace module.
/// Used by the multi-provider infrastructure to generate SQL Server migrations
/// and target <c>SqlServer</c> provider at runtime.
/// </summary>
public sealed class SqlServerMarketplaceDbContext : MarketplaceDbContext
{
    /// <summary>Initializes the SQL Server context with provider-specific options.</summary>
    public SqlServerMarketplaceDbContext(
        DbContextOptions<SqlServerMarketplaceDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

/// <summary>
/// Oracle-specific DbContext for the Marketplace module.
/// Used by the multi-provider infrastructure to generate Oracle migrations
/// and target <c>Oracle</c> provider at runtime.
/// </summary>
public sealed class OracleMarketplaceDbContext : MarketplaceDbContext
{
    /// <summary>Initializes the Oracle context with provider-specific options.</summary>
    public OracleMarketplaceDbContext(
        DbContextOptions<OracleMarketplaceDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

/// <summary>
/// PostgreSQL-specific DbContext for the Marketplace module.
/// Used by the multi-provider infrastructure to generate PostgreSQL migrations
/// and target <c>PostgreSql</c> provider at runtime.
/// </summary>
public sealed class PostgreSqlMarketplaceDbContext : MarketplaceDbContext
{
    /// <summary>Initializes the PostgreSQL context with provider-specific options.</summary>
    public PostgreSqlMarketplaceDbContext(
        DbContextOptions<PostgreSqlMarketplaceDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

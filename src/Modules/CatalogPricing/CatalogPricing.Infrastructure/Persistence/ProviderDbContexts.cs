using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace CatalogPricing.Infrastructure.Persistence;

/// <summary>
/// SQL Server specific DbContext for CatalogPricing module.
/// </summary>
public sealed class SqlServerCatalogPricingDbContext : CatalogPricingDbContext
{
    public SqlServerCatalogPricingDbContext(
        DbContextOptions<SqlServerCatalogPricingDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

/// <summary>
/// Oracle specific DbContext for CatalogPricing module.
/// </summary>
public sealed class OracleCatalogPricingDbContext : CatalogPricingDbContext
{
    public OracleCatalogPricingDbContext(
        DbContextOptions<OracleCatalogPricingDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

/// <summary>
/// PostgreSQL specific DbContext for CatalogPricing module.
/// </summary>
public sealed class PostgreSqlCatalogPricingDbContext : CatalogPricingDbContext
{
    public PostgreSqlCatalogPricingDbContext(
        DbContextOptions<PostgreSqlCatalogPricingDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

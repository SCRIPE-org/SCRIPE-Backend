using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace CustomFields.Infrastructure.Persistence;

/// <summary>
/// SQL Server specific DbContext for CustomFields module.
/// </summary>
public sealed class SqlServerCustomFieldsDbContext : CustomFieldsDbContext
{
    public SqlServerCustomFieldsDbContext(
        DbContextOptions<SqlServerCustomFieldsDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

/// <summary>
/// Oracle specific DbContext for CustomFields module.
/// </summary>
public sealed class OracleCustomFieldsDbContext : CustomFieldsDbContext
{
    public OracleCustomFieldsDbContext(
        DbContextOptions<OracleCustomFieldsDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

/// <summary>
/// PostgreSQL specific DbContext for CustomFields module.
/// </summary>
public sealed class PostgreSqlCustomFieldsDbContext : CustomFieldsDbContext
{
    public PostgreSqlCustomFieldsDbContext(
        DbContextOptions<PostgreSqlCustomFieldsDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

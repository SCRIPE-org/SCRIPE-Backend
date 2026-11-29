using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using DataTransfer.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace DataTransfer.Infrastructure.Persistence;

/// <summary>
/// SQL Server specific DbContext for DataTransfer module.
/// </summary>
public sealed class SqlServerDataTransferDbContext : DataTransferDbContext
{
    public SqlServerDataTransferDbContext(
        DbContextOptions<SqlServerDataTransferDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null
    )
        : base(options, databaseOptions, currentUser) { }
}

/// <summary>
/// Oracle specific DbContext for DataTransfer module.
/// </summary>
public sealed class OracleDataTransferDbContext : DataTransferDbContext
{
    public OracleDataTransferDbContext(
        DbContextOptions<OracleDataTransferDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null
    )
        : base(options, databaseOptions, currentUser) { }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Oracle's EF Core provider does not support filtered indexes. Oracle treats NULL
        // values as distinct for unique indexes, so its native unique index already permits
        // multiple tenantless keys without EF's relational IS NOT NULL filter.
        modelBuilder
            .Entity<ExternalLegacyKeyMap>()
            .HasIndex(x => new
            {
                x.TenantId,
                x.EntityKey,
                x.ExternalKey,
            })
            .IsUnique()
            .HasFilter(null);
    }
}

/// <summary>
/// PostgreSQL specific DbContext for DataTransfer module.
/// </summary>
public sealed class PostgreSqlDataTransferDbContext : DataTransferDbContext
{
    public PostgreSqlDataTransferDbContext(
        DbContextOptions<PostgreSqlDataTransferDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null
    )
        : base(options, databaseOptions, currentUser) { }
}

using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Integrations.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Integrations.Infrastructure.Persistence;

/// <summary>
/// SQL Server specific DbContext for Integrations module.
/// </summary>
public sealed class SqlServerIntegrationsDbContext : IntegrationsDbContext
{
    public SqlServerIntegrationsDbContext(
        DbContextOptions<SqlServerIntegrationsDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null
    )
        : base(options, databaseOptions, currentUser) { }
}

/// <summary>
/// Oracle specific DbContext for Integrations module.
/// </summary>
public sealed class OracleIntegrationsDbContext : IntegrationsDbContext
{
    public OracleIntegrationsDbContext(
        DbContextOptions<OracleIntegrationsDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null
    )
        : base(options, databaseOptions, currentUser) { }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Oracle treats zero-length text as NULL. A separator alone grants no scopes,
        // even to older readers that split the list and discard empty entries.
        var scopes = new ValueConverter<string, string>(
            value => value == "" ? "," : value,
            stored => stored == "," ? "" : stored
        );
        modelBuilder.Entity<ApiKey>().Property(key => key.Scopes).HasConversion(scopes);
        var log = modelBuilder.Entity<ApiKeyScopeChangeLog>();
        log.Property(entry => entry.PreviousScopes).HasConversion(scopes);
        log.Property(entry => entry.NewScopes).HasConversion(scopes);
    }
}

/// <summary>
/// PostgreSQL specific DbContext for Integrations module.
/// </summary>
public sealed class PostgreSqlIntegrationsDbContext : IntegrationsDbContext
{
    public PostgreSqlIntegrationsDbContext(
        DbContextOptions<PostgreSqlIntegrationsDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null
    )
        : base(options, databaseOptions, currentUser) { }
}

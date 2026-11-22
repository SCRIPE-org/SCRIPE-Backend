using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence;

/// <summary>
/// PostgreSQL specific DbContext for the Identity module.
/// </summary>
public sealed class PostgreSqlIdentityDbContext : IdentityDbContext
{
    /// <inheritdoc />
    protected override bool IncludeOutboxInMigrations => true;

    /// <summary>
    /// Initializes a new instance of the <see cref="PostgreSqlIdentityDbContext"/> class.
    /// </summary>
    /// <param name="options">EF Core context options configured for PostgreSQL.</param>
    /// <param name="databaseOptions">Monolith database configuration options.</param>
    /// <param name="currentUser">Optional current user accessor for multi-tenancy and audit tracking.</param>
    public PostgreSqlIdentityDbContext(
        DbContextOptions<PostgreSqlIdentityDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null
    )
        : base(options, databaseOptions, currentUser) { }
}

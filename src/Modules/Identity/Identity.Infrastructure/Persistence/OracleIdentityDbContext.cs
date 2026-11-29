using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence;

/// <summary>
/// Oracle specific DbContext for the Identity module.
/// </summary>
public sealed class OracleIdentityDbContext : IdentityDbContext
{
    /// <inheritdoc />
    protected override bool IncludeOutboxInMigrations => true;

    /// <summary>
    /// Initializes a new instance of the <see cref="OracleIdentityDbContext"/> class.
    /// </summary>
    /// <param name="options">EF Core context options configured for Oracle.</param>
    /// <param name="databaseOptions">Monolith database configuration options.</param>
    /// <param name="currentUser">Optional current user accessor for multi-tenancy and audit tracking.</param>
    public OracleIdentityDbContext(
        DbContextOptions<OracleIdentityDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null
    )
        : base(options, databaseOptions, currentUser) { }
}

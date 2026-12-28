using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Identity.Domain.Entities;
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

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // PostgreSQL bytea has no store-side generator for signup sessions.
        modelBuilder
            .Entity<SignupSession>()
            .Property(session => session.RowVersion)
            .IsConcurrencyToken()
            .ValueGeneratedNever();
    }

    /// <inheritdoc />
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        AdvanceSignupVersions();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    /// <inheritdoc />
    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default
    )
    {
        AdvanceSignupVersions();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void AdvanceSignupVersions()
    {
        foreach (var entry in ChangeTracker.Entries<SignupSession>())
        {
            // BaseDbContext turns a tracked delete into a soft-delete update.
            if (entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            {
                entry.Property(session => session.RowVersion).CurrentValue = Guid.NewGuid()
                    .ToByteArray();
            }
        }
    }
}

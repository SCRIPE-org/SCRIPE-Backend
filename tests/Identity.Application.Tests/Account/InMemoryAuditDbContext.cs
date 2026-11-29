using Core.Domain.Entities;
using Core.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;

namespace Identity.Application.Tests.Account;

/// <summary>
/// Minimal Entity Framework Core in-memory <see cref="IAuditDbContext"/> implementation for query tests.
/// </summary>
public sealed class InMemoryAuditDbContext : DbContext, IAuditDbContext
{
    /// <summary>
    /// Initializes a new instance of <see cref="InMemoryAuditDbContext"/>.
    /// </summary>
    /// <param name="options">Configured DbContext options.</param>
    public InMemoryAuditDbContext(DbContextOptions<InMemoryAuditDbContext> options)
        : base(options) { }

    /// <summary>Gets or sets the audit log DbSet.</summary>
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
}

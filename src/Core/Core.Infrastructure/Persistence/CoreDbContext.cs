using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace Core.Infrastructure.Persistence;

/// <summary>
/// Core platform database context hosting shared cross-cutting receipts and infrastructure tables.
/// Mapped to the dedicated "core" schema.
/// </summary>
public class CoreDbContext : BaseDbContext
{
    public CoreDbContext(
        DbContextOptions options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }

    /// <summary>
    /// The logical module name used for schema and connection resolution.
    /// </summary>
    protected override string? ModuleName => "Core";

    /// <summary>
    /// Dedicated schema for the Core shared infrastructure (default: "core").
    /// </summary>
    protected override string? Schema => base.Schema ?? "core";
}

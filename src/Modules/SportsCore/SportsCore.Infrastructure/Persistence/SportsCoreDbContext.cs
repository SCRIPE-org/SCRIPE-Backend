using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using SportsCore.Domain.Entities;

namespace SportsCore.Infrastructure.Persistence;

/// <summary>
/// Sovereign Sports Core database context for sports and discipline taxonomy.
/// </summary>
public abstract class SportsCoreDbContext : BaseDbContext
{
    public SportsCoreDbContext(
        DbContextOptions options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }

    protected override string? ModuleName => "SportsCore";

    protected override string? Schema => base.Schema ?? "sportscore";

    public DbSet<Sport> Sports => Set<Sport>();
    public DbSet<Discipline> Disciplines => Set<Discipline>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Sport>(entity =>
        {
            entity.ToTable("Sports", Schema);
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Code).IsRequired().HasMaxLength(50);
            entity.Property(e => e.NameEn).IsRequired().HasMaxLength(150);
            entity.Property(e => e.NameAr).IsRequired().HasMaxLength(150);
            entity.HasIndex(e => e.Code).IsUnique();
        });

        modelBuilder.Entity<Discipline>(entity =>
        {
            entity.ToTable("Disciplines", Schema);
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Code).IsRequired().HasMaxLength(50);
            entity.Property(e => e.NameEn).IsRequired().HasMaxLength(150);
            entity.Property(e => e.NameAr).IsRequired().HasMaxLength(150);
            entity.HasIndex(e => new { e.SportId, e.Code }).IsUnique();
        });
    }
}

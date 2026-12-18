using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using SportsCore.Domain.Entities;

namespace SportsCore.Infrastructure.Persistence;

/// <summary>
/// Sovereign Sports Core database context for sports, disciplines, and athlete sporting profiles.
/// </summary>
public abstract class SportsCoreDbContext : BaseDbContext
{
    public SportsCoreDbContext(
        DbContextOptions options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null
    )
        : base(options, databaseOptions, currentUser) { }

    protected override string? ModuleName => "SportsCore";

    protected override string? Schema => base.Schema ?? "sportscore";

    protected override bool IncludeOutboxInMigrations => true;

    public DbSet<Sport> Sports => Set<Sport>();
    public DbSet<Discipline> Disciplines => Set<Discipline>();
    public DbSet<AthleteProfile> AthleteProfiles => Set<AthleteProfile>();
    public DbSet<AthleteSportParticipation> AthleteSportParticipations =>
        Set<AthleteSportParticipation>();
    public DbSet<CoachSportProfile> CoachSportProfiles => Set<CoachSportProfile>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        ApplyTenantFilters(modelBuilder);
    }
}

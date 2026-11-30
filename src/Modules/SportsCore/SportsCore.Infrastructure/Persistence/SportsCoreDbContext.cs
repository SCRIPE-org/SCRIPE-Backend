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

        modelBuilder.Entity<AthleteProfile>(entity =>
        {
            entity.ToTable("AthleteProfiles", Schema);
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.TenantId, e.PartyId }).IsUnique();
        });

        modelBuilder.Entity<AthleteSportParticipation>(entity =>
        {
            entity.ToTable("AthleteSportParticipations", Schema);
            entity.HasKey(e => e.Id);
            entity.Property(e => e.SkillLevel).HasMaxLength(50);
            entity
                .HasOne(e => e.AthleteProfile)
                .WithMany(p => p.Participations)
                .HasForeignKey(e => e.AthleteProfileId)
                .OnDelete(DeleteBehavior.Cascade);
            entity
                .HasOne(e => e.Sport)
                .WithMany()
                .HasForeignKey(e => e.SportId)
                .OnDelete(DeleteBehavior.Restrict);
            entity
                .HasOne(e => e.Discipline)
                .WithMany()
                .HasForeignKey(e => e.DisciplineId)
                .OnDelete(DeleteBehavior.SetNull);
            entity.HasIndex(e => new
            {
                e.AthleteProfileId,
                e.SportId,
                e.DisciplineId,
            });
        });

        modelBuilder.Entity<CoachSportProfile>(entity =>
        {
            entity.ToTable("CoachSportProfiles", Schema);
            entity.HasKey(e => e.Id);
            entity.Property(e => e.QualificationLevel).HasMaxLength(100);
            entity.Property(e => e.LicenseNumber).HasMaxLength(100);
            entity
                .HasOne(e => e.Sport)
                .WithMany()
                .HasForeignKey(e => e.SportId)
                .OnDelete(DeleteBehavior.Restrict);
            entity
                .HasOne(e => e.Discipline)
                .WithMany()
                .HasForeignKey(e => e.DisciplineId)
                .OnDelete(DeleteBehavior.SetNull);
            entity.HasIndex(e => new
            {
                e.TenantId,
                e.StaffMemberId,
                e.SportId,
            });
        });

        ApplyTenantFilters(modelBuilder);
    }
}

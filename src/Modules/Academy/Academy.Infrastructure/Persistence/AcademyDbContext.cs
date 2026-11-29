using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Academy.Domain.Entities;

namespace Academy.Infrastructure.Persistence;

/// <summary>
/// Academy module database context.
/// Manages sovereign Academy operational entities under schema "academy".
/// </summary>
public abstract class AcademyDbContext : BaseDbContext
{
    public AcademyDbContext(
        DbContextOptions options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }

    protected override string? ModuleName => "Academy";

    protected override string? Schema => base.Schema ?? "academy";

    protected override bool IncludeOutboxInMigrations => true;

    public DbSet<AcademySeason> Seasons => Set<AcademySeason>();
    public DbSet<AcademyProgram> Programs => Set<AcademyProgram>();
    public DbSet<ProgramOffering> Offerings => Set<ProgramOffering>();
    public DbSet<ExternalLocation> ExternalLocations => Set<ExternalLocation>();
    public DbSet<AcademyAthlete> Athletes => Set<AcademyAthlete>();
    public DbSet<AcademyTenantSport> TenantSports => Set<AcademyTenantSport>();
    public DbSet<AthleteNumberSequence> AthleteNumberSequences => Set<AthleteNumberSequence>();
    public DbSet<AcademyTrial> Trials => Set<AcademyTrial>();
    public DbSet<AcademyEnrollment> Enrollments => Set<AcademyEnrollment>();
    public DbSet<TrainingGroup> TrainingGroups => Set<TrainingGroup>();
    public DbSet<GroupMembership> GroupMemberships => Set<GroupMembership>();
    public DbSet<TrainingGroupCoach> GroupCoaches => Set<TrainingGroupCoach>();
    public DbSet<TrainingSession> TrainingSessions => Set<TrainingSession>();
    public DbSet<TrainingSessionCoach> SessionCoaches => Set<TrainingSessionCoach>();
    public DbSet<SessionAttendance> SessionAttendances => Set<SessionAttendance>();
    public DbSet<AttendanceCorrection> AttendanceCorrections => Set<AttendanceCorrection>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AcademyDbContext).Assembly);
        ApplyTrialScoreInvariant(modelBuilder);
        ApplyTenantFilters(modelBuilder);
    }

    private void ApplyTrialScoreInvariant(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<AcademyTrial>();

        var column = entity
            .Metadata.FindProperty(nameof(AcademyTrial.OverallScore))!
            .GetColumnName();

        var quoted = Provider == DatabaseProvider.SqlServer ? $"[{column}]" : $"\"{column}\"";

        entity.ToTable(t =>
            t.HasCheckConstraint(
                "CK_Trials_OverallScore_Range",
                $"{quoted} IS NULL OR ({quoted} >= 0 AND {quoted} <= 10)"
            )
        );
    }
}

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
    public DbSet<AttendanceBulkReceipt> AttendanceBulkReceipts => Set<AttendanceBulkReceipt>();
    public DbSet<AttendanceCorrection> AttendanceCorrections => Set<AttendanceCorrection>();
    public DbSet<SessionNotificationDispatch> SessionNotificationDispatches => Set<SessionNotificationDispatch>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AcademyDbContext).Assembly);
        ApplyTenantFilters(modelBuilder);
    }
}

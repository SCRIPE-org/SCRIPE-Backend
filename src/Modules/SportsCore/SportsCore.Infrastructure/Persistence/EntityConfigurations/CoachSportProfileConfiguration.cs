using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SportsCore.Domain.Entities;

namespace SportsCore.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// EF Core configuration for <see cref="CoachSportProfile"/>
/// (<c>sportscore.CoachSportProfiles</c>).
/// </summary>
public sealed class CoachSportProfileConfiguration : IEntityTypeConfiguration<CoachSportProfile>
{
    /// <summary>
    /// Configures table mapping, keys, property bounds, foreign keys, and composite index.
    /// </summary>
    public void Configure(EntityTypeBuilder<CoachSportProfile> builder)
    {
        builder.ToTable("CoachSportProfiles");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.QualificationLevel).HasMaxLength(100);
        builder.Property(e => e.LicenseNumber).HasMaxLength(100);
        builder
            .HasOne(e => e.Sport)
            .WithMany()
            .HasForeignKey(e => e.SportId)
            .OnDelete(DeleteBehavior.Restrict);
        builder
            .HasOne(e => e.Discipline)
            .WithMany()
            .HasForeignKey(e => e.DisciplineId)
            .OnDelete(DeleteBehavior.SetNull);
        builder.HasIndex(e => new
        {
            e.TenantId,
            e.StaffMemberId,
            e.SportId,
        });
    }
}

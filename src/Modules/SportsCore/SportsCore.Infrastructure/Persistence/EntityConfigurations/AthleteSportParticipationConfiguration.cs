using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SportsCore.Domain.Entities;

namespace SportsCore.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// EF Core configuration for <see cref="AthleteSportParticipation"/>
/// (<c>sportscore.AthleteSportParticipations</c>).
/// </summary>
public sealed class AthleteSportParticipationConfiguration
    : IEntityTypeConfiguration<AthleteSportParticipation>
{
    /// <summary>
    /// Configures table mapping, keys, foreign keys, delete behaviors, and composite index.
    /// </summary>
    public void Configure(EntityTypeBuilder<AthleteSportParticipation> builder)
    {
        builder.ToTable("AthleteSportParticipations");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.SkillLevel).HasMaxLength(50);
        builder
            .HasOne(e => e.AthleteProfile)
            .WithMany(p => p.Participations)
            .HasForeignKey(e => e.AthleteProfileId)
            .OnDelete(DeleteBehavior.Cascade);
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
            e.AthleteProfileId,
            e.SportId,
            e.DisciplineId,
        });
    }
}

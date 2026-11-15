using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Academy.Domain.Entities;

namespace Academy.Infrastructure.Persistence.Configurations;

public sealed class AcademyTrialConfiguration : IEntityTypeConfiguration<AcademyTrial>
{
    public void Configure(EntityTypeBuilder<AcademyTrial> builder)
    {
        builder.ToTable("Trials", t =>
        {
            t.HasCheckConstraint("CK_Trials_OverallScore_Range", "overall_score IS NULL OR (overall_score >= 0 AND overall_score <= 10)");
        });
        builder.HasKey(e => e.Id);

        builder.Property(e => e.ScheduledTime).HasMaxLength(50);
        builder.Property(e => e.TechnicalRecommendation).HasMaxLength(200);
        builder.Property(e => e.TechnicalNotes).HasMaxLength(1000);
        builder.Property(e => e.AdminDecisionNotes).HasMaxLength(1000);
        builder.Property(e => e.OverallScore).HasPrecision(4, 2);
        builder.Property(e => e.RubricBreakdownJson).HasColumnType("jsonb");

        builder.HasIndex(e => new { e.TenantId, e.AthleteId });
        builder.HasIndex(e => new { e.TenantId, e.OfferingId });
        builder.HasIndex(e => new { e.TenantId, e.Status });
    }
}

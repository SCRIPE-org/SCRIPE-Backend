using Hrms.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hrms.Infrastructure.Persistence.Configurations;

public class CandidateInterviewConfiguration : IEntityTypeConfiguration<CandidateInterview>
{
    public void Configure(EntityTypeBuilder<CandidateInterview> builder)
    {
        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => e.CandidateId);
        builder.HasIndex(e => new { e.TenantId, e.CandidateId, e.RoundNumber });
        builder.HasIndex(e => new { e.TenantId, e.Status });

        builder.Property(e => e.InterviewerName)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(e => e.LocationOrLink)
            .HasMaxLength(500);

        builder.Property(e => e.Notes)
            .HasMaxLength(2000);

        builder.Property(e => e.EvaluationSummary)
            .HasMaxLength(2000);

        builder.Property(e => e.RescheduleReason)
            .HasMaxLength(1000);

        builder.Property(e => e.CancellationReason)
            .HasMaxLength(1000);
    }
}

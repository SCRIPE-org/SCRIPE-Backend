using Hrms.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hrms.Infrastructure.Persistence.Configurations;

public class CandidateActivityConfiguration : IEntityTypeConfiguration<CandidateActivity>
{
    public void Configure(EntityTypeBuilder<CandidateActivity> builder)
    {
        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => e.CandidateId);
        builder.HasIndex(e => new { e.TenantId, e.CandidateId, e.OccurredAtUtc });

        builder.Property(e => e.ActivityType)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(e => e.Summary)
            .IsRequired()
            .HasMaxLength(500);

        builder.Property(e => e.Details)
            .HasMaxLength(2000);

        builder.Property(e => e.PerformedByName)
            .HasMaxLength(200);

        builder.Property(e => e.Notes)
            .HasMaxLength(1000);
    }
}

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using CRM.Domain.Entities;

namespace CRM.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// EF Core entity configuration for <see cref="CrmOpportunityStageHistory"/>.
/// </summary>
public class CrmOpportunityStageHistoryConfiguration : IEntityTypeConfiguration<CrmOpportunityStageHistory>
{
    public void Configure(EntityTypeBuilder<CrmOpportunityStageHistory> builder)
    {
        builder.ToTable("crm_opportunity_stage_history");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.TenantId).IsRequired();
        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => new { e.TenantId, e.OpportunityId });
        builder.HasIndex(e => new { e.TenantId, e.OccurredAtUtc });

        builder.Property(e => e.FromStageKey)
            .HasMaxLength(64);

        builder.Property(e => e.ToStageKey)
            .IsRequired()
            .HasMaxLength(64);

        builder.Property(e => e.FromStageLabelEnSnapshot)
            .HasMaxLength(120);

        builder.Property(e => e.FromStageLabelArSnapshot)
            .HasMaxLength(120);

        builder.Property(e => e.ToStageLabelEnSnapshot)
            .IsRequired()
            .HasMaxLength(120);

        builder.Property(e => e.ToStageLabelArSnapshot)
            .HasMaxLength(120);

        builder.Property(e => e.Reason)
            .HasMaxLength(1000);
    }
}

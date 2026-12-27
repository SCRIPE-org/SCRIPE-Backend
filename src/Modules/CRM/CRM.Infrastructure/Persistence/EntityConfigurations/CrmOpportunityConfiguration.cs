using CRM.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CRM.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// EF Core entity configuration for <see cref="CrmOpportunity"/>.
/// </summary>
public class CrmOpportunityConfiguration : IEntityTypeConfiguration<CrmOpportunity>
{
    public void Configure(EntityTypeBuilder<CrmOpportunity> builder)
    {
        builder.ToTable("crm_opportunities");
        builder.HasKey(e => e.Id);
        builder.Ignore(e => e.DomainEvents);

        builder.Property(e => e.TenantId).IsRequired();
        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => new { e.TenantId, e.OwnerUserId });
        builder.HasIndex(e => new { e.TenantId, e.OwnerTeamId });
        builder
            .HasIndex(e => new
            {
                e.TenantId,
                e.PipelineId,
                e.StageKey,
            })
            .HasDatabaseName("IX_CRM_OPP_TEN_PIPE_STG");
        builder
            .HasIndex(e => new
            {
                e.TenantId,
                e.PipelineId,
                e.OwnerUserId,
            })
            .HasDatabaseName("IX_CRM_OPP_TEN_PIPE_OWN");
        builder.HasIndex(e => new
        {
            e.TenantId,
            e.Status,
            e.StageKey,
        });
        builder.HasIndex(e => new
        {
            e.TenantId,
            e.CurrencyCode,
            e.Status,
        });
        builder.HasIndex(e => new { e.TenantId, e.CanonicalContactId });
        builder.HasIndex(e => new { e.TenantId, e.AccountId });
        builder.HasIndex(e => new { e.TenantId, e.LeadId });

        builder.Property(e => e.Title).IsRequired().HasMaxLength(240);

        builder.Property(e => e.StageKey).IsRequired().HasMaxLength(64);

        builder.Property(e => e.StageLabelEnSnapshot).IsRequired().HasMaxLength(120);

        builder.Property(e => e.StageLabelArSnapshot).HasMaxLength(120);

        builder.Property(e => e.LastActiveStageKey).HasMaxLength(64);

        builder.Property(e => e.EstimatedAmount).HasPrecision(18, 2);

        builder.Property(e => e.CurrencyCode).IsRequired().HasMaxLength(3).HasDefaultValue("SAR");

        builder.Property(e => e.LossReasonCode).HasMaxLength(64);

        builder.Property(e => e.CompetitorName).HasMaxLength(160);

        builder.Property(e => e.CloseNotes).HasMaxLength(4000);

        builder.Property(e => e.ApprovalEvidenceRef).HasMaxLength(512);

        builder.Property(e => e.DirectCreateSource).HasMaxLength(64);

        builder.Property(e => e.DirectCreateRationale).HasMaxLength(1000);

        builder.Property(e => e.ExitChecklistJson).HasMaxLength(4000);

        builder.Property(e => e.PrimaryContactRole).HasMaxLength(120);

        builder.Property(e => e.SolutionFitConfirmed).HasDefaultValue(false);

        builder.Property(e => e.RowVersion).HasMaxLength(16).IsConcurrencyToken();

        builder.HasQueryFilter(e => !e.IsDeleted);
    }
}

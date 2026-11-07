using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using CRM.Domain.Entities;

namespace CRM.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// EF Core entity configuration for <see cref="CrmPipelineStage"/>.
/// </summary>
public class CrmPipelineStageConfiguration : IEntityTypeConfiguration<CrmPipelineStage>
{
    public void Configure(EntityTypeBuilder<CrmPipelineStage> builder)
    {
        builder.ToTable("crm_pipeline_stages");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.TenantId).IsRequired();
        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => new { e.PipelineId, e.StageKey }).IsUnique();
        builder.HasIndex(e => new { e.PipelineId, e.SortOrder });

        builder.Property(e => e.StageKey)
            .IsRequired()
            .HasMaxLength(64);

        builder.Property(e => e.SortOrder)
            .IsRequired();

        builder.Property(e => e.LabelEn)
            .IsRequired()
            .HasMaxLength(120);

        builder.Property(e => e.LabelAr)
            .HasMaxLength(120);

        builder.Property(e => e.RequiredExitFieldsJson)
            .HasMaxLength(2000);

        builder.Property(e => e.StatusCategory)
            .IsRequired()
            .HasMaxLength(32)
            .HasDefaultValue("in_progress");

        builder.Property(e => e.SlaTargetDays);
        builder.Property(e => e.CanvasX);
        builder.Property(e => e.CanvasY);

        builder.Property(e => e.PropertiesJson)
            .HasMaxLength(4000);

        builder.Property(e => e.MigratedToStageId);
        builder.Property(e => e.TriggerDealConversion)
            .HasDefaultValue(false);

        builder.Property(e => e.RowVersion)
            .HasMaxLength(16);

        builder.HasQueryFilter(e => !e.IsDeleted);
    }
}

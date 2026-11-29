using CRM.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CRM.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// EF Core entity configuration for <see cref="CrmPipelineTransition"/> (`SCRIPE-750`).
/// </summary>
public class CrmPipelineTransitionConfiguration : IEntityTypeConfiguration<CrmPipelineTransition>
{
    public void Configure(EntityTypeBuilder<CrmPipelineTransition> builder)
    {
        builder.ToTable("crm_pipeline_transitions");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.TenantId).IsRequired();
        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => new { e.PipelineId, e.ToStageKey });

        builder.Property(e => e.NameEn).IsRequired().HasMaxLength(120);
        builder.Property(e => e.NameAr).HasMaxLength(120);
        builder.Property(e => e.FromStageKeysJson).IsRequired().HasMaxLength(1000);
        builder.Property(e => e.ToStageKey).IsRequired().HasMaxLength(64);
        builder.Property(e => e.Direction).IsRequired().HasMaxLength(32).HasDefaultValue("forward");
        builder.Property(e => e.SourcePort).HasMaxLength(16);
        builder.Property(e => e.TargetPort).HasMaxLength(16);
        builder
            .Property(e => e.DomainEventKey)
            .IsRequired()
            .HasMaxLength(100)
            .HasDefaultValue("GenericEvent");
        builder.Property(e => e.TriggersJson).HasMaxLength(2000);
        builder.Property(e => e.PropertiesJson).HasMaxLength(4000);

        builder
            .HasMany(e => e.Rules)
            .WithOne(e => e.Transition)
            .HasForeignKey(e => e.TransitionId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasQueryFilter(e => !e.IsDeleted);
    }
}

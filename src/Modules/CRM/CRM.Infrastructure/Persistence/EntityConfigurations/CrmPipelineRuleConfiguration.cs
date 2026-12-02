using CRM.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CRM.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// EF Core entity configuration for <see cref="CrmPipelineRule"/> (`SCRIPE-750`).
/// </summary>
public class CrmPipelineRuleConfiguration : IEntityTypeConfiguration<CrmPipelineRule>
{
    public void Configure(EntityTypeBuilder<CrmPipelineRule> builder)
    {
        builder.ToTable("crm_pipeline_rules");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.TenantId).IsRequired();
        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => new
        {
            e.TransitionId,
            e.Category,
            e.SortOrder,
        });

        builder.Property(e => e.Category).IsRequired().HasMaxLength(32);
        builder.Property(e => e.RuleTypeKey).IsRequired().HasMaxLength(100);
        builder.Property(e => e.TitleEn).IsRequired().HasMaxLength(200);
        builder.Property(e => e.TitleAr).HasMaxLength(200);
        builder.Property(e => e.ConfigurationJson).IsRequired().HasMaxLength(4000);
        builder.Property(e => e.SortOrder).IsRequired();

        builder.HasQueryFilter(e => !e.IsDeleted);
    }
}

using CRM.Domain.Entities;
using CRM.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CRM.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// EF Core configuration for <see cref="CrmPipelineAccess"/> (crm.crm_pipeline_access).
/// </summary>
public class CrmPipelineAccessConfiguration : IEntityTypeConfiguration<CrmPipelineAccess>
{
    /// <summary>
    /// Configures table mapping, composite indexes, constraints, and soft-delete filter.
    /// </summary>
    public void Configure(EntityTypeBuilder<CrmPipelineAccess> builder)
    {
        builder.ToTable("crm_pipeline_access");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.TenantId).IsRequired();
        builder.Property(e => e.PipelineId).IsRequired();
        builder.Property(e => e.PrincipalKind).IsRequired().HasMaxLength(16);
        builder.Property(e => e.PrincipalId).IsRequired();
        builder
            .Property(e => e.AccessLevel)
            .HasConversion<int>()
            .HasDefaultValue(CrmPipelineAccessLevel.Viewer)
            .HasSentinel(CrmPipelineAccessLevel.None);

        builder.Property(e => e.GrantedByUserId).IsRequired();
        builder.Property(e => e.GrantedAtUtc).IsRequired();
        builder.Property(e => e.RowVersion).HasMaxLength(16).IsConcurrencyToken();

        builder.HasIndex(e => new { e.TenantId, e.PipelineId });
        builder.HasIndex(e => new
        {
            e.TenantId,
            e.PrincipalKind,
            e.PrincipalId,
            e.PipelineId,
        });

        builder.HasQueryFilter(e => !e.IsDeleted);
    }
}

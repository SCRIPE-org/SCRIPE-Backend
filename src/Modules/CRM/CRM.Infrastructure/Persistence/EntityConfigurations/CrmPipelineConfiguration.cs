using CRM.Domain.Entities;
using CRM.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CRM.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// EF Core entity type configuration for <see cref="CrmPipeline"/>.
/// </summary>
public class CrmPipelineConfiguration : IEntityTypeConfiguration<CrmPipeline>
{
    /// <summary>
    /// Configures the database table, indexes, and columns for <see cref="CrmPipeline"/>.
    /// </summary>
    public void Configure(EntityTypeBuilder<CrmPipeline> builder)
    {
        builder.ToTable("crm_pipelines");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.TenantId).IsRequired();
        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => new { e.TenantId, e.Key }).IsUnique();

        builder.Property(e => e.Key).IsRequired().HasMaxLength(64);

        builder.Property(e => e.NameEn).IsRequired().HasMaxLength(120);

        builder.Property(e => e.NameAr).HasMaxLength(120);

        builder.Property(e => e.EntityType).IsRequired().HasMaxLength(32).HasDefaultValue("deal");

        builder.Property(e => e.IsDefault).HasDefaultValue(true);

        builder
            .Property(e => e.AccessMode)
            .HasConversion<int>()
            .HasDefaultValue(CrmPipelineAccessMode.Standard);

        builder.Property(e => e.PropertiesJson).HasMaxLength(16000);

        builder.Property(e => e.TransitionsJson).HasMaxLength(64000);

        builder.Property(e => e.RowVersion).HasMaxLength(16).IsConcurrencyToken();

        builder.Property(e => e.Version).HasDefaultValue(1);

        builder
            .HasMany(e => e.Stages)
            .WithOne(e => e.Pipeline)
            .HasForeignKey(e => e.PipelineId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasMany(e => e.Transitions)
            .WithOne(e => e.Pipeline)
            .HasForeignKey(e => e.PipelineId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasQueryFilter(e => !e.IsDeleted);
    }
}

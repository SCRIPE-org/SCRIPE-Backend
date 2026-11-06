using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using CRM.Domain.Entities;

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

        builder.Property(e => e.TenantId).IsRequired();
        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => new { e.TenantId, e.Key }).IsUnique();

        builder.Property(e => e.Key)
            .IsRequired()
            .HasMaxLength(64);

        builder.Property(e => e.NameEn)
            .IsRequired()
            .HasMaxLength(120);

        builder.Property(e => e.NameAr)
            .HasMaxLength(120);

        builder.Property(e => e.EntityType)
            .HasColumnName("entity_type")
            .IsRequired()
            .HasMaxLength(32)
            .HasDefaultValue("deal");

        builder.Property(e => e.IsDefault)
            .HasColumnName("is_default")
            .HasDefaultValue(true);

        builder.Property(e => e.PropertiesJson)
            .HasColumnName("properties_json");

        builder.Property(e => e.TransitionsJson)
            .HasColumnName("transitions_json");

        builder.Property(e => e.RowVersion)
            .HasMaxLength(16)
            .IsConcurrencyToken();

        builder.Property(e => e.Version)
            .HasDefaultValue(1);

        builder.HasMany(e => e.Stages)
            .WithOne(e => e.Pipeline)
            .HasForeignKey(e => e.PipelineId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(e => e.Transitions)
            .WithOne(e => e.Pipeline)
            .HasForeignKey(e => e.PipelineId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasQueryFilter(e => !e.IsDeleted);
    }
}

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using CRM.Domain.Entities;

namespace CRM.Infrastructure.Persistence.EntityConfigurations;

public class CrmPipelineConfiguration : IEntityTypeConfiguration<CrmPipeline>
{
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

        builder.Property(e => e.RowVersion)
            .HasMaxLength(16)
            .IsConcurrencyToken();

        builder.Ignore(e => e.Version);

        builder.HasMany(e => e.Stages)
            .WithOne(e => e.Pipeline)
            .HasForeignKey(e => e.PipelineId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasQueryFilter(e => !e.IsDeleted);
    }
}

using CRM.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CRM.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// EF Core configuration for CrmTenantSettings (crm.crm_tenant_settings).
/// </summary>
public class CrmTenantSettingsConfiguration : IEntityTypeConfiguration<CrmTenantSettings>
{
    /// <summary>
    /// Configures table mapping, indexes, string lengths, and optimistic concurrency for CrmTenantSettings.
    /// </summary>
    public void Configure(EntityTypeBuilder<CrmTenantSettings> builder)
    {
        builder.ToTable("crm_tenant_settings");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.TenantId).IsRequired();
        builder.HasIndex(e => e.TenantId).IsUnique();

        builder.Property(e => e.BaseCurrencyCode).IsRequired().HasMaxLength(10);

        builder.Property(e => e.DefaultDealCurrencyCode).IsRequired().HasMaxLength(10);

        builder.Property(e => e.StageGateStrictness).IsRequired().HasMaxLength(32);

        builder.Property(e => e.DefaultLeadSource).IsRequired().HasMaxLength(64);

        builder.Property(e => e.DuplicateDetectionMode).IsRequired().HasMaxLength(32);

        builder.Property(e => e.LeadAutoAssignmentRule).IsRequired().HasMaxLength(32);

        builder.Property(e => e.DefaultCommunicationChannel).IsRequired().HasMaxLength(32);

        builder.Property(e => e.CustomFieldsConfigJson);

        builder.Property(e => e.DefaultDealViewMode).IsRequired().HasMaxLength(32);

        builder.Property(e => e.DefaultPipelineCode).IsRequired().HasMaxLength(64);

        builder.Property(e => e.CardDensity).IsRequired().HasMaxLength(32);

        builder
            .Property(e => e.LeadVisibilityDefault)
            .IsRequired()
            .HasMaxLength(32)
            .HasDefaultValue("own");

        builder
            .Property(e => e.OpportunityVisibilityDefault)
            .IsRequired()
            .HasMaxLength(32)
            .HasDefaultValue("own");

        builder
            .Property(e => e.AccountVisibilityDefault)
            .IsRequired()
            .HasMaxLength(32)
            .HasDefaultValue("team");

        builder
            .Property(e => e.ContactVisibilityDefault)
            .IsRequired()
            .HasMaxLength(32)
            .HasDefaultValue("team");

        builder
            .Property(e => e.ActivityVisibilityDefault)
            .IsRequired()
            .HasMaxLength(32)
            .HasDefaultValue("team");

        builder.Property(e => e.DefaultInboundTeamId);

        builder.Property(e => e.RowVersion).HasMaxLength(16).IsConcurrencyToken();

        builder.HasQueryFilter(e => !e.IsDeleted);
    }
}

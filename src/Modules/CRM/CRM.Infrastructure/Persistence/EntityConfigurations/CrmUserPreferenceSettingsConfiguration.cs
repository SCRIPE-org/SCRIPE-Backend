using CRM.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CRM.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// EF Core configuration for CrmUserPreferenceSettings (crm.crm_user_preferences).
/// </summary>
public class CrmUserPreferenceSettingsConfiguration : IEntityTypeConfiguration<CrmUserPreferenceSettings>
{
    /// <summary>
    /// Configures table mapping, indexes, string lengths, and optimistic concurrency for CrmUserPreferenceSettings.
    /// </summary>
    public void Configure(EntityTypeBuilder<CrmUserPreferenceSettings> builder)
    {
        builder.ToTable("crm_user_preferences");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.TenantId).IsRequired();
        builder.Property(e => e.UserId).IsRequired();
        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => new { e.TenantId, e.UserId }).IsUnique();

        builder.Property(e => e.OverrideCurrencyCode)
            .HasMaxLength(10);

        builder.Property(e => e.DefaultDealViewMode)
            .IsRequired()
            .HasMaxLength(32);

        builder.Property(e => e.DefaultPipelineCode)
            .IsRequired()
            .HasMaxLength(64);

        builder.Property(e => e.CardDensity)
            .IsRequired()
            .HasMaxLength(32);

        builder.Property(e => e.RowVersion)
            .HasMaxLength(16)
            .IsConcurrencyToken();

        builder.HasQueryFilter(e => !e.IsDeleted);
    }
}

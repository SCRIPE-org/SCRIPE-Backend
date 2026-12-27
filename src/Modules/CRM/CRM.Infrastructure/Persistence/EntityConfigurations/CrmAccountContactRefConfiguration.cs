using CRM.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CRM.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// EF Core entity configuration for <see cref="CrmAccountContactRef"/>.
/// </summary>
public class CrmAccountContactRefConfiguration : IEntityTypeConfiguration<CrmAccountContactRef>
{
    public void Configure(EntityTypeBuilder<CrmAccountContactRef> builder)
    {
        builder.ToTable("crm_account_contact_refs");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.TenantId).IsRequired();
        builder.Property(e => e.CanonicalContactId).IsRequired();

        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => new { e.TenantId, e.CanonicalContactId });
        builder.HasIndex(e => new { e.TenantId, e.OwnerUserId });
        builder.HasIndex(e => new { e.TenantId, e.OwnerTeamId });

        builder.Property(e => e.CommercialTierCode).HasMaxLength(64);

        builder.Property(e => e.PreferredCurrencyCode).HasMaxLength(3);

        builder.Property(e => e.CommercialNotes).HasMaxLength(2000);

        builder.Property(e => e.RowVersion).HasMaxLength(16).IsConcurrencyToken();

        builder.HasQueryFilter(e => !e.IsDeleted);
    }
}

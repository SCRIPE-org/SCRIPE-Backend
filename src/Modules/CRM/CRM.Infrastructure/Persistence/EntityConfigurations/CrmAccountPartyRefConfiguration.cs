using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using CRM.Domain.Entities;

namespace CRM.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// EF Core entity configuration for <see cref="CrmAccountPartyRef"/>.
/// </summary>
public class CrmAccountPartyRefConfiguration : IEntityTypeConfiguration<CrmAccountPartyRef>
{
    public void Configure(EntityTypeBuilder<CrmAccountPartyRef> builder)
    {
        builder.ToTable("crm_account_party_refs");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.TenantId).IsRequired();
        builder.Property(e => e.PartyId).IsRequired();

        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => new { e.TenantId, e.PartyId });
        builder.HasIndex(e => new { e.TenantId, e.OwnerUserId });
        builder.HasIndex(e => new { e.TenantId, e.OwnerTeamId });

        builder.Property(e => e.CommercialTierCode)
            .HasMaxLength(64);

        builder.Property(e => e.PreferredCurrencyCode)
            .HasMaxLength(3);

        builder.Property(e => e.CommercialNotes)
            .HasMaxLength(2000);

        builder.Property(e => e.RowVersion)
            .HasMaxLength(16)
            .IsConcurrencyToken();

        builder.HasQueryFilter(e => !e.IsDeleted);
    }
}

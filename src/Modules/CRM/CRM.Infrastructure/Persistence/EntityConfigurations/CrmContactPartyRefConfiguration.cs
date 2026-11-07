using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using CRM.Domain.Entities;

namespace CRM.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// EF Core entity configuration for <see cref="CrmContactPartyRef"/>.
/// </summary>
public class CrmContactPartyRefConfiguration : IEntityTypeConfiguration<CrmContactPartyRef>
{
    public void Configure(EntityTypeBuilder<CrmContactPartyRef> builder)
    {
        builder.ToTable("crm_contact_party_refs");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.TenantId).IsRequired();
        builder.Property(e => e.PersonPartyId).IsRequired();

        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => new { e.TenantId, e.PersonPartyId });
        builder.HasIndex(e => new { e.TenantId, e.PrimaryAccountId });
        builder.HasIndex(e => new { e.TenantId, e.OwnerUserId });
        builder.HasIndex(e => new { e.TenantId, e.OwnerTeamId });

        builder.Property(e => e.JobTitleSnapshot)
            .HasMaxLength(120);

        builder.Property(e => e.DepartmentName)
            .HasMaxLength(120);

        builder.Property(e => e.CommercialNotes)
            .HasMaxLength(2000);

        builder.Property(e => e.RowVersion)
            .HasMaxLength(16)
            .IsConcurrencyToken();

        builder.HasQueryFilter(e => !e.IsDeleted);
    }
}

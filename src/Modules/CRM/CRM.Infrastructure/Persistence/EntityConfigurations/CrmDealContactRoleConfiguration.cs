using CRM.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CRM.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// EF Core entity configuration for <see cref="CrmDealContactRole"/> (`SCRIPE-763`).
/// </summary>
public class CrmDealContactRoleConfiguration : IEntityTypeConfiguration<CrmDealContactRole>
{
    public void Configure(EntityTypeBuilder<CrmDealContactRole> builder)
    {
        builder.ToTable("crm_deal_contact_roles");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.TenantId).IsRequired();
        builder.HasIndex(e => e.TenantId);
        builder
            .HasIndex(e => new
            {
                e.TenantId,
                e.OpportunityId,
                e.CanonicalContactId,
            })
            .IsUnique();
        builder.HasIndex(e => new
        {
            e.TenantId,
            e.OpportunityId,
            e.StakeholderRole,
        });

        builder.Property(e => e.OpportunityId).IsRequired();
        builder.Property(e => e.CanonicalContactId).IsRequired();
        builder
            .Property(e => e.StakeholderRole)
            .IsRequired()
            .HasMaxLength(64)
            .HasDefaultValue("DecisionMaker");
        builder.Property(e => e.IsPrimary).HasDefaultValue(false);

        builder.HasQueryFilter(e => !e.IsDeleted);
    }
}

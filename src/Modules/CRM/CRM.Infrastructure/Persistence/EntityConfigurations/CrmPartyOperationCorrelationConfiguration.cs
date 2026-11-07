using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using CRM.Domain.Entities;

namespace CRM.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// EF Core entity configuration for <see cref="CrmPartyOperationCorrelation"/>.
/// </summary>
public class CrmPartyOperationCorrelationConfiguration : IEntityTypeConfiguration<CrmPartyOperationCorrelation>
{
    public void Configure(EntityTypeBuilder<CrmPartyOperationCorrelation> builder)
    {
        builder.ToTable("crm_party_operation_correlations");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.TenantId).IsRequired();
        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => new { e.TenantId, e.CrmEntityType, e.CrmEntityId });
        builder.HasIndex(e => new { e.TenantId, e.PartyId });

        builder.Property(e => e.CrmEntityType)
            .IsRequired()
            .HasMaxLength(32);

        builder.Property(e => e.CorrelationKind)
            .IsRequired()
            .HasMaxLength(32);

        builder.Property(e => e.CorrelatedAtUtc)
            .IsRequired();

        builder.HasQueryFilter(e => !e.IsDeleted);
    }
}

using CRM.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CRM.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// EF Core entity configuration for <see cref="CrmContactOperationCorrelation"/>.
/// </summary>
public class CrmContactOperationCorrelationConfiguration
    : IEntityTypeConfiguration<CrmContactOperationCorrelation>
{
    public void Configure(EntityTypeBuilder<CrmContactOperationCorrelation> builder)
    {
        builder.ToTable("crm_contact_operation_correlations");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.TenantId).IsRequired();
        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => new
        {
            e.TenantId,
            e.CrmEntityType,
            e.CrmEntityId,
        });
        builder.HasIndex(e => new { e.TenantId, e.CanonicalContactId });

        builder.Property(e => e.CrmEntityType).IsRequired().HasMaxLength(32);

        builder.Property(e => e.CorrelationKind).IsRequired().HasMaxLength(32);

        builder.Property(e => e.CorrelatedAtUtc).IsRequired();

        builder.HasQueryFilter(e => !e.IsDeleted);
    }
}

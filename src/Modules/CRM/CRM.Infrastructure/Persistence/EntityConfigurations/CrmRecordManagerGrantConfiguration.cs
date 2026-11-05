using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using CRM.Domain.Entities;

namespace CRM.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// EF Core entity configuration for <see cref="CrmRecordManagerGrant"/>.
/// </summary>
public class CrmRecordManagerGrantConfiguration : IEntityTypeConfiguration<CrmRecordManagerGrant>
{
    public void Configure(EntityTypeBuilder<CrmRecordManagerGrant> builder)
    {
        builder.ToTable("crm_record_manager_grants");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.TenantId).IsRequired();
        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => new { e.TenantId, e.ManagerUserId, e.RevokedAtUtc, e.ExpiresAtUtc });

        builder.Property(e => e.ManagerUserId)
            .IsRequired();

        builder.Property(e => e.ScopeKind)
            .IsRequired()
            .HasConversion<int>();

        builder.Property(e => e.TargetEntityType)
            .HasConversion<int?>();

        builder.Property(e => e.GrantedByUserId)
            .IsRequired();

        builder.Property(e => e.GrantedAtUtc)
            .IsRequired();

        builder.HasQueryFilter(e => !e.IsDeleted);
    }
}

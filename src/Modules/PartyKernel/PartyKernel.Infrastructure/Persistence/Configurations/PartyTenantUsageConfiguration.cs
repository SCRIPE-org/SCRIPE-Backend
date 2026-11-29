using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PartyKernel.Domain.Entities;

namespace PartyKernel.Infrastructure.Persistence.Configurations;

public sealed class PartyTenantUsageConfiguration : IEntityTypeConfiguration<PartyTenantUsage>
{
    public void Configure(EntityTypeBuilder<PartyTenantUsage> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.TenantId).IsRequired();
        builder.Property(x => x.Used).IsRequired();
        builder.Property(x => x.Revision).IsConcurrencyToken().IsRequired();
        builder.HasIndex(x => x.TenantId).IsUnique();
        builder.ToTable(table =>
            table.HasCheckConstraint("CK_party_tenant_usages_used_nonnegative", "used >= 0")
        );
    }
}

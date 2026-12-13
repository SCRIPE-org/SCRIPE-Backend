using Finance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Finance.Infrastructure.Persistence.Configurations;

/// <summary>Configures the per-tenant, per-legal-entity hierarchy serialization point.</summary>
public sealed class AccountingTreeGuardConfiguration : IEntityTypeConfiguration<AccountingTreeGuard>
{
    public void Configure(EntityTypeBuilder<AccountingTreeGuard> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.TenantId).IsRequired();
        builder.Property(x => x.LegalEntityId).IsRequired();
        builder.Property(x => x.Version).IsConcurrencyToken().HasDefaultValue(1L);
        builder.HasIndex(x => new { x.TenantId, x.LegalEntityId }).IsUnique().HasDatabaseName("UX_FIN_ACCT_TREE_SCOPE");
    }
}

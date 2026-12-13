using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Finance.Domain.Entities;

namespace Finance.Infrastructure.Persistence.Configurations;

/// <summary>Configures account persistence and entity-scoped code uniqueness.</summary>
public class AccountingAccountConfiguration : IEntityTypeConfiguration<AccountingAccount>
{
    public void Configure(EntityTypeBuilder<AccountingAccount> builder)
    {
        builder.HasKey(e => e.Id);
        builder.HasIndex(e => new { e.TenantId, e.LegalEntityId, e.Code }).IsUnique().HasDatabaseName("UX_FIN_ACCT_SCOPE_CODE");
        builder.HasIndex(e => new { e.TenantId, e.LegalEntityId, e.ParentAccountId });
        builder.Property(e => e.TenantId).IsRequired();
        builder.Property(e => e.Code).IsRequired().HasMaxLength(50);
        builder.Property(e => e.NameEn).IsRequired().HasMaxLength(200);
        builder.Property(e => e.NameAr).IsRequired().HasMaxLength(200);
        builder.Property(e => e.Version).IsConcurrencyToken().HasDefaultValue(1L);



                builder.Property(e => e.LegalEntityId)
            .IsRequired();
                        builder.Property(e => e.AccountType)
            .IsRequired();
                builder.Property(e => e.NormalBalance)
            .IsRequired();
                

    }
}

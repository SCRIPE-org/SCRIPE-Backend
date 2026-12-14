using Finance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Finance.Infrastructure.Persistence.Configurations;

/// <summary>Configures immutable expense audit history persistence.</summary>
public class ExpenseHistoryConfiguration : IEntityTypeConfiguration<ExpenseHistory>
{
    public void Configure(EntityTypeBuilder<ExpenseHistory> builder)
    {
        builder.HasKey(e => e.Id);
        builder
            .HasIndex(e => new { e.TenantId, e.ExpenseId, e.OccurredAtUtc })
            .HasDatabaseName("IX_FIN_EXPHIS_EXP_AT");

        builder.Property(e => e.TenantId).IsRequired();
        builder.Property(e => e.ExpenseId).IsRequired();
        builder.Property(e => e.LegalEntityId).IsRequired();
        builder.Property(e => e.Action).IsRequired().HasMaxLength(50);
        builder.Property(e => e.ActorDisplayName).HasMaxLength(150);
        builder.Property(e => e.Notes).HasMaxLength(500);
        builder.Property(e => e.MetadataJson).HasMaxLength(2000);
        builder.Property(e => e.OccurredAtUtc).IsRequired();
        builder.Property(e => e.Version).IsConcurrencyToken().HasDefaultValue(1L);

        builder
            .HasOne<Expense>()
            .WithMany()
            .HasForeignKey(e => e.ExpenseId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

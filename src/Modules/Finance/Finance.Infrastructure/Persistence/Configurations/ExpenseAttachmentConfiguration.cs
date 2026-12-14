using Finance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Finance.Infrastructure.Persistence.Configurations;

/// <summary>Configures expense attachment metadata persistence.</summary>
public class ExpenseAttachmentConfiguration : IEntityTypeConfiguration<ExpenseAttachment>
{
    public void Configure(EntityTypeBuilder<ExpenseAttachment> builder)
    {
        builder.HasKey(e => e.Id);
        builder
            .HasIndex(e => new { e.TenantId, e.ExpenseId })
            .HasDatabaseName("IX_FIN_EXPATT_EXP");

        builder.Property(e => e.TenantId).IsRequired();
        builder.Property(e => e.ExpenseId).IsRequired();
        builder.Property(e => e.LegalEntityId).IsRequired();
        builder.Property(e => e.Title).IsRequired().HasMaxLength(200);
        builder.Property(e => e.FileName).IsRequired().HasMaxLength(255);
        builder.Property(e => e.ContentType).IsRequired().HasMaxLength(120);
        builder.Property(e => e.FileSize).IsRequired();
        builder.Property(e => e.DocumentMediaId).IsRequired().HasMaxLength(500);
        builder.Property(e => e.Notes).HasMaxLength(500);
        builder.Property(e => e.Version).IsConcurrencyToken().HasDefaultValue(1L);

        builder
            .HasOne<Expense>()
            .WithMany()
            .HasForeignKey(e => e.ExpenseId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

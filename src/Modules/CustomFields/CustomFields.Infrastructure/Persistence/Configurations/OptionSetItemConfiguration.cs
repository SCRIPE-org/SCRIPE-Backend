using CustomFields.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CustomFields.Infrastructure.Persistence.Configurations;

/// <summary>
/// EF Core configuration for OptionSetItem (P-4). Widths mirror FieldOptionConfiguration exactly,
/// because a materialised FieldOption copies these values straight across -- a narrower column here
/// than there would silently truncate on materialisation, and a wider one would fail it.
/// </summary>
public sealed class OptionSetItemConfiguration : IEntityTypeConfiguration<OptionSetItem>
{
    public void Configure(EntityTypeBuilder<OptionSetItem> builder)
    {
        builder.HasKey(i => i.Id);

        builder.Property(i => i.Key).IsRequired().HasMaxLength(100);
        builder.Property(i => i.LabelEn).IsRequired().HasMaxLength(200);
        builder.Property(i => i.LabelAr).HasMaxLength(200);
        builder.Property(i => i.Color).HasMaxLength(50);
        builder.Property(i => i.IconKey).HasMaxLength(100);
        builder.Property(i => i.Status).IsRequired();

        builder.Property(i => i.ConcurrencyStamp).IsConcurrencyToken();

        // Cascade is safe: this is the only cascading path into this table. The FK OUT of here into
        // FieldOption is deliberately NoAction -- see FieldOptionConfiguration.
        builder
            .HasOne(i => i.OptionSetVersionNavigation)
            .WithMany()
            .HasForeignKey(i => i.OptionSetVersionId)
            .OnDelete(DeleteBehavior.Cascade)
            .IsRequired();

        builder.HasIndex(i => i.TenantId);
        builder.HasIndex(i => new { i.OptionSetVersionId, i.Key }).IsUnique();
    }
}

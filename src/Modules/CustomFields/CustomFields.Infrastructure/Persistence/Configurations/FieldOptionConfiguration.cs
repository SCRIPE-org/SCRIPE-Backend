using CustomFields.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CustomFields.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public sealed class FieldOptionConfiguration : IEntityTypeConfiguration<FieldOption>
{
    public void Configure(EntityTypeBuilder<FieldOption> builder)
    {
        builder.HasKey(o => o.Id);

        builder.Property(o => o.Key).IsRequired().HasMaxLength(100);
        builder.Property(o => o.LabelEn).IsRequired().HasMaxLength(200);
        builder.Property(o => o.LabelAr).HasMaxLength(200);
        builder.Property(o => o.Color).HasMaxLength(50);
        builder.Property(o => o.IconKey).HasMaxLength(100);
        builder.Property(o => o.Status).IsRequired();

        builder.Property(o => o.ConcurrencyStamp).IsConcurrencyToken();

        builder
            .HasOne(o => o.FieldVersionNavigation)
            .WithMany()
            .HasForeignKey(o => o.FieldVersionId)
            .OnDelete(DeleteBehavior.Cascade)
            .IsRequired();

        // P-4 provenance. NoAction, NOT Cascade, for the same convergence reason spelled out in
        // FieldVersionConfiguration: this table already cascades from FieldVersion.
        builder
            .HasOne<OptionSetItem>()
            .WithMany()
            .HasForeignKey(o => o.OptionSetItemId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(o => o.TenantId);
        builder.HasIndex(o => new { o.FieldVersionId, o.Key }).IsUnique();

        // One set item materialises at most once per field version. Note the contrast with
        // OptionSetConfiguration's (TenantId, StableKey): there, a nullable leading column made the
        // unique index useless for platform rows. Here the nullable column is what makes the index
        // CORRECT -- SqlServer and Oracle auto-filter to "OptionSetItemId IS NOT NULL" and
        // PostgreSql treats NULLs as distinct, so on all three providers unlimited hand-authored
        // rows (null provenance) coexist with at-most-one row per set item. Same provider
        // behaviour, opposite consequence, purely because of which rows we need to constrain.
        builder.HasIndex(o => new { o.FieldVersionId, o.OptionSetItemId }).IsUnique();
    }
}

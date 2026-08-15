using CustomFields.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CustomFields.Infrastructure.Persistence.Configurations;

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

        builder.HasOne(o => o.FieldVersionNavigation)
            .WithMany()
            .HasForeignKey(o => o.FieldVersionId)
            .OnDelete(DeleteBehavior.Cascade)
            .IsRequired();

        builder.HasIndex(o => o.TenantId);
        builder.HasIndex(o => new { o.FieldVersionId, o.Key }).IsUnique();
    }
}

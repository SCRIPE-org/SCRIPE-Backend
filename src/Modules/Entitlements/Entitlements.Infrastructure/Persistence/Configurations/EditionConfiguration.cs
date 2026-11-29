using Entitlements.Domain.Entities;
using Entitlements.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for Edition records.
/// </summary>
public class EditionConfiguration : IEntityTypeConfiguration<Edition>
{
    public void Configure(EntityTypeBuilder<Edition> builder)
    {
        builder.HasKey(e => e.Id);

        // IsFree and IsInternal are computed domain properties (not DB columns)
        builder.Ignore(e => e.IsFree);
        builder.Ignore(e => e.IsInternal);

        builder.Property(e => e.Name).IsRequired().HasMaxLength(200);
        builder.Property(e => e.DisplayNameEn).HasMaxLength(300);
        builder.Property(e => e.DisplayNameAr).HasMaxLength(300);
        builder.Property(e => e.Description).HasMaxLength(1000);
        builder.Property(e => e.Tagline).HasMaxLength(200);
        builder.Property(e => e.RecommendationLabels).HasMaxLength(1000);
        builder.Property(e => e.EditionCategoryId).IsRequired(false);
        builder
            .Property(e => e.Scope)
            .HasConversion<string>()
            .HasMaxLength(20)
            .HasDefaultValue(EditionScope.Commercial);

        builder.HasIndex(e => e.Name).IsUnique();
        builder.HasIndex(e => e.Scope);
        builder.HasIndex(e => e.CreatedByTenantId);
        builder.HasIndex(e => e.IsDeleted);
        builder.HasIndex(e => e.IsRetired);
        builder.HasIndex(e => e.EditionCategoryId);

        builder
            .HasOne(e => e.EditionCategory)
            .WithMany(c => c.Editions)
            .HasForeignKey(e => e.EditionCategoryId)
            .OnDelete(DeleteBehavior.SetNull);

        builder
            .HasMany(e => e.Features)
            .WithOne(ef => ef.Edition)
            .HasForeignKey(ef => ef.EditionId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasMany(e => e.Subscriptions)
            .WithOne(s => s.Edition)
            .HasForeignKey(s => s.EditionId)
            .OnDelete(DeleteBehavior.Restrict);

        // Self-referencing fallback edition (Pro → Free)
        builder
            .HasOne(e => e.FallbackEdition)
            .WithMany()
            .HasForeignKey(e => e.FallbackEditionId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.SetNull);

        // Overflow policy for downgrades (stored as string for readability)
        builder
            .Property(e => e.OverflowPolicy)
            .HasConversion<string>()
            .HasMaxLength(50)
            .HasDefaultValue(OverflowPolicy.Block);

        builder
            .HasMany(e => e.Prices)
            .WithOne(p => p.Edition)
            .HasForeignKey(p => p.EditionId)
            .OnDelete(DeleteBehavior.Cascade);

        // MaxActiveSubscriptions: -1 = unlimited, 0 = blocked, N = limit
        builder.Property(e => e.MaxActiveSubscriptions).HasDefaultValue(-1);
    }
}

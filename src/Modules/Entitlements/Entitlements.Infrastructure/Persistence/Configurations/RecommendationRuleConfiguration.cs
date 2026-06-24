
using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for RecommendationRule records.
/// </summary>
public class RecommendationRuleConfiguration : IEntityTypeConfiguration<RecommendationRule>
{
    public void Configure(EntityTypeBuilder<RecommendationRule> builder)
    {
        builder.ToTable("RecommendationRules");
        builder.HasKey(r => r.Id);

        builder.Property(r => r.Name).IsRequired().HasMaxLength(200);
        builder.Property(r => r.ConditionJson).HasMaxLength(4000);
        builder.Property(r => r.ReasonEn).IsRequired().HasMaxLength(1000);
        builder.Property(r => r.ReasonAr).IsRequired().HasMaxLength(1000);

        builder.HasIndex(r => r.EditionCategoryId);
        builder.HasIndex(r => r.Priority);
        builder.HasIndex(r => r.IsDeleted);
        builder.HasIndex(r => r.RecommendedEditionId);

        builder
            .HasOne(r => r.EditionCategory)
            .WithMany()
            .HasForeignKey(r => r.EditionCategoryId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.SetNull);

        builder
            .HasOne(r => r.RecommendedEdition)
            .WithMany()
            .HasForeignKey(r => r.RecommendedEditionId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

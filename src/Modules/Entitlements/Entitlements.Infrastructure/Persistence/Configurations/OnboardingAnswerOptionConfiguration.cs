
using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for OnboardingAnswerOption records.
/// </summary>
public class OnboardingAnswerOptionConfiguration : IEntityTypeConfiguration<OnboardingAnswerOption>
{
    public void Configure(EntityTypeBuilder<OnboardingAnswerOption> builder)
    {
        builder.ToTable("OnboardingAnswerOptions");
        builder.HasKey(o => o.Id);

        builder.Property(o => o.Value).IsRequired().HasMaxLength(200);
        builder.Property(o => o.LabelEn).IsRequired().HasMaxLength(500);
        builder.Property(o => o.LabelAr).IsRequired().HasMaxLength(500);
        builder.Property(o => o.SublabelEn).HasMaxLength(500);
        builder.Property(o => o.SublabelAr).HasMaxLength(500);
        builder.Property(o => o.IconKey).HasMaxLength(100);

        // No duplicate values within the same question — composite index also covers FK lookups
        builder.HasIndex(o => new { o.OnboardingQuestionId, o.Value }).IsUnique();
        builder.HasIndex(o => o.IsDeleted);
        builder.HasIndex(o => o.SortOrder);
    }
}

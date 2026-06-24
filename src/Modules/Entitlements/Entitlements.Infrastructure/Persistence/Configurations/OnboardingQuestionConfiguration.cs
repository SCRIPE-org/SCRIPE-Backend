
using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for OnboardingQuestion records.
/// </summary>
public class OnboardingQuestionConfiguration : IEntityTypeConfiguration<OnboardingQuestion>
{
    public void Configure(EntityTypeBuilder<OnboardingQuestion> builder)
    {
        builder.ToTable("OnboardingQuestions");
        builder.HasKey(q => q.Id);

        builder.Property(q => q.Key).IsRequired().HasMaxLength(100);
        builder.Property(q => q.LabelEn).IsRequired().HasMaxLength(500);
        builder.Property(q => q.LabelAr).IsRequired().HasMaxLength(500);
        builder.Property(q => q.HintEn).HasMaxLength(1000);
        builder.Property(q => q.HintAr).HasMaxLength(1000);
        builder.Property(q => q.DependsOnQuestionKey).HasMaxLength(100);
        builder.Property(q => q.DependsOnAnswerValue).HasMaxLength(200);
        builder.Property(q => q.IconKey).HasMaxLength(100);
        builder.Property(q => q.QuestionType).HasConversion<string>().HasMaxLength(20);

        builder.HasIndex(q => q.Key).IsUnique();
        builder.HasIndex(q => q.IsDeleted);
        builder.HasIndex(q => q.SortOrder);
        builder.HasIndex(q => q.EditionCategoryId);

        builder
            .HasOne(q => q.EditionCategory)
            .WithMany(c => c.OnboardingQuestions)
            .HasForeignKey(q => q.EditionCategoryId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.SetNull);

        builder
            .HasMany(q => q.Options)
            .WithOne(o => o.Question)
            .HasForeignKey(o => o.OnboardingQuestionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

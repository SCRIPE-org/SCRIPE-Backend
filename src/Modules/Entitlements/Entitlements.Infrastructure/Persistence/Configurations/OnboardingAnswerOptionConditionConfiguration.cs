using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for OnboardingAnswerOptionCondition records.
/// </summary>
public class OnboardingAnswerOptionConditionConfiguration
    : IEntityTypeConfiguration<OnboardingAnswerOptionCondition>
{
    public void Configure(EntityTypeBuilder<OnboardingAnswerOptionCondition> builder)
    {
        builder.ToTable("OnboardingAnswerOptionConditions");
        builder.HasKey(c => c.Id);

        builder.Property(c => c.DependsOnQuestionKey).IsRequired().HasMaxLength(100);

        // MatchValues is exposed as IReadOnlyList<string> but persisted as a single
        // comma-delimited string column for 3-provider portability (no join table, no JSON).
        builder.Ignore(c => c.MatchValues);
        builder.Property(c => c.MatchValuesRaw).IsRequired().HasMaxLength(1000);

        builder.Property(c => c.MatchMode).HasConversion<string>().HasMaxLength(20);

        builder.HasIndex(c => c.AnswerOptionId);
        builder.HasIndex(c => c.DependsOnQuestionKey);
        builder.HasIndex(c => c.IsDeleted);

        builder
            .HasOne(c => c.AnswerOption)
            .WithMany(o => o.Conditions)
            .HasForeignKey(c => c.AnswerOptionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

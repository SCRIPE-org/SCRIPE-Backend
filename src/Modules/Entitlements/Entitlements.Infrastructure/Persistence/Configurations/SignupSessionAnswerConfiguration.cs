
using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration mapping rules for the SignupSessionAnswer entity.
/// </summary>
public class SignupSessionAnswerConfiguration : IEntityTypeConfiguration<SignupSessionAnswer>
{
    public void Configure(EntityTypeBuilder<SignupSessionAnswer> builder)
    {
        builder.ToTable("SignupSessionAnswers");
        builder.HasKey(a => a.Id);

        builder.Property(a => a.SignupSessionRef).IsRequired().HasMaxLength(256);
        builder.Property(a => a.QuestionKey).IsRequired().HasMaxLength(100);
        builder.Property(a => a.ValueJson).IsRequired().HasMaxLength(4000);

        // Enforce one answer per question per session (supports upsert logic)
        builder.HasIndex(a => new { a.SignupSessionRef, a.QuestionKey }).IsUnique();
        builder.HasIndex(a => a.SignupSessionRef);
        builder.HasIndex(a => a.IsDeleted);
    }
}

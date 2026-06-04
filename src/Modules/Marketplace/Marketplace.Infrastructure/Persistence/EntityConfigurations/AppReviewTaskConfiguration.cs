using Marketplace.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Marketplace.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// EF Core configuration for <see cref="AppReviewTask"/> (admin review of app submissions).
/// Maps to "AppReviewTasks" table with: Feedback(4000), Status as string conversion(50),
/// and cascade delete one-to-one FK to AppSubmission.
/// </summary>
public class AppReviewTaskConfiguration : IEntityTypeConfiguration<AppReviewTask>
{
    /// <summary>Configures the AppReviewTask table schema, type conversions, and FK relationship.</summary>
    public void Configure(EntityTypeBuilder<AppReviewTask> builder)
    {
        builder.ToTable("AppReviewTasks");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Feedback).HasMaxLength(4000);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(50);

        builder.HasOne(x => x.AppSubmission)
            .WithOne(x => x.ReviewTask)
            .HasForeignKey<AppReviewTask>(x => x.AppSubmissionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

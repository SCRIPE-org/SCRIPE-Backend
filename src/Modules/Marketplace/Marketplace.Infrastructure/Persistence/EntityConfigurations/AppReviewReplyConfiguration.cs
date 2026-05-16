using Marketplace.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Marketplace.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// EF Core configuration for <see cref="AppReviewReply"/> (one-to-one developer reply to a review).
/// Maps to "AppReviewReplies" table with: Content(2000 required),
/// and cascade delete FK to AppReview.
/// </summary>
public class AppReviewReplyConfiguration : IEntityTypeConfiguration<AppReviewReply>
{
    /// <summary>Configures the AppReviewReply table schema, constraints, and FK relationship.</summary>
    public void Configure(EntityTypeBuilder<AppReviewReply> builder)
    {
        builder.ToTable("AppReviewReplies");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Content).HasMaxLength(2000).IsRequired();

        builder.HasOne(x => x.AppReview)
            .WithOne(x => x.Reply)
            .HasForeignKey<AppReviewReply>(x => x.AppReviewId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

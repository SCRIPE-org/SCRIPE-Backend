using Core.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining indexes, enum string conversions, and concurrency tokens
/// for <see cref="NotificationPreference"/> records in the identity schema.
/// </summary>
public class NotificationPreferenceConfiguration : IEntityTypeConfiguration<NotificationPreference>
{
    /// <summary>
    /// Configures the <see cref="NotificationPreference"/> entity mapping.
    /// </summary>
    /// <param name="builder">The EF Core entity type builder.</param>
    public void Configure(EntityTypeBuilder<NotificationPreference> builder)
    {
        builder
            .HasIndex(p => new
            {
                p.UserId,
                p.Channel,
                p.Category,
            })
            .IsUnique();

        builder.Property(p => p.Channel).HasConversion<string>().HasMaxLength(20);
        builder.Property(p => p.Category).HasConversion<string>().HasMaxLength(20);
        builder.Property(p => p.RowVersion).HasMaxLength(16).IsConcurrencyToken();
    }
}

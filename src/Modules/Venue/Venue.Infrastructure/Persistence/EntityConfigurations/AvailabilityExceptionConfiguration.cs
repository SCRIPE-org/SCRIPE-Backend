using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Venue.Domain.Entities;

namespace Venue.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class AvailabilityExceptionConfiguration : IEntityTypeConfiguration<AvailabilityException>
{
    /// <summary>
    /// Configures the database schema and indexes for <see cref="AvailabilityException"/>.
    /// </summary>
    /// <param name="builder">Entity type builder for <see cref="AvailabilityException"/>.</param>
    public void Configure(EntityTypeBuilder<AvailabilityException> builder)
    {
        builder.ToTable("AvailabilityExceptions");
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.ResourceId).IsRequired();
        builder
            .HasOne<SchedulableResource>()
            .WithMany()
            .HasForeignKey(e => e.ResourceId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(e => e.StartUtc).IsRequired();
        builder.Property(e => e.EndUtc).IsRequired();
        builder.Property(e => e.TimeZoneId).IsRequired().HasMaxLength(100);
        builder.Property(e => e.Mode).IsRequired();
        builder.Property(e => e.Reason).IsRequired().HasMaxLength(500);
        builder.Property(e => e.Source).IsRequired();

        // Test/Security/Migration Matrix §5.4: Index TenantId+ResourceId+StartUtc+EndUtc.
        builder.HasIndex(e => new
        {
            e.TenantId,
            e.ResourceId,
            e.StartUtc,
            e.EndUtc,
        });
    }
}

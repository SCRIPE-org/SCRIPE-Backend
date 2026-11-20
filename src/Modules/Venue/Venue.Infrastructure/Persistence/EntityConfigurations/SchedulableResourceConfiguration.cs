using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Venue.Domain.Entities;

namespace Venue.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class SchedulableResourceConfiguration : IEntityTypeConfiguration<SchedulableResource>
{
    /// <summary>
    /// Configures the database schema, value objects, and self-referencing hierarchy for <see cref="SchedulableResource"/>.
    /// </summary>
    /// <param name="builder">Entity type builder for <see cref="SchedulableResource"/>.</param>
    public void Configure(EntityTypeBuilder<SchedulableResource> builder)
    {
        builder.ToTable("SchedulableResources");
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.FacilityResourceProfileId).IsRequired();
        builder.HasIndex(e => e.FacilityResourceProfileId);

        builder.Property(e => e.Name).IsRequired().HasMaxLength(200);
        builder.Property(e => e.Description).HasMaxLength(1000);
        builder.Property(e => e.NamedUnitLabel).HasMaxLength(100);
        builder.Property(e => e.ImageUrl).HasMaxLength(1000);
        builder.Property(e => e.PhotoMetadata);

        // Self-referencing composition FK. Restrict (not Cascade) — deleting a parent must
        // never silently cascade-delete its children; the delete handler enforces the
        // "cannot delete while it still has children" rule explicitly instead.
        builder
            .HasOne(e => e.ParentNavigation)
            .WithMany(e => e.Children)
            .HasForeignKey(e => e.ParentSchedulableResourceId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.OwnsOne(
            e => e.Capacity,
            cap =>
            {
                cap.WithOwner().HasForeignKey("Id");
                cap.HasKey("Id");
                cap.Property(x => x.AllocationMode).HasColumnName("Capacity_AllocationMode");
                cap.Property(x => x.MaxConcurrentUsage)
                    .HasColumnName("Capacity_MaxConcurrentUsage");
                cap.Property(x => x.OverbookingAllowed)
                    .HasColumnName("Capacity_OverbookingAllowed");
            }
        );

        builder.OwnsOne(
            e => e.SlotPolicy,
            sp =>
            {
                sp.WithOwner().HasForeignKey("Id");
                sp.HasKey("Id");
                sp.Property(x => x.SlotDurationMinutes)
                    .HasColumnName("SlotPolicy_SlotDurationMinutes");
                sp.Property(x => x.StartIncrementMinutes)
                    .HasColumnName("SlotPolicy_StartIncrementMinutes");
                sp.Property(x => x.TimeZoneId)
                    .HasColumnName("SlotPolicy_TimeZoneId")
                    .HasMaxLength(100);
                sp.Property(x => x.AllowMultiSlot).HasColumnName("SlotPolicy_AllowMultiSlot");
            }
        );

        builder.Property(e => e.RowVersion);
    }
}

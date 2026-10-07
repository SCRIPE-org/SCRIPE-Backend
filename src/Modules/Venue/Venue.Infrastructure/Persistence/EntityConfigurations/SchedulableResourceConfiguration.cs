using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Venue.Domain.Entities;

namespace Venue.Infrastructure.Persistence.EntityConfigurations;

public class SchedulableResourceConfiguration : IEntityTypeConfiguration<SchedulableResource>
{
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

        // Self-referencing composition FK. Restrict (not Cascade) — deleting a parent must
        // never silently cascade-delete its children; the delete handler enforces the
        // "cannot delete while it still has children" rule explicitly instead.
        builder.HasOne(e => e.ParentNavigation)
            .WithMany(e => e.Children)
            .HasForeignKey(e => e.ParentSchedulableResourceId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.OwnsOne(e => e.Capacity, cap =>
        {
            // Table-split 1:1 owned type: force its shadow FK/PK to alias the owner's own "Id"
            // column rather than a distinct "SchedulableResourceId" column — otherwise EF
            // treats them as two different primary keys on the same table.
            cap.WithOwner().HasForeignKey("Id");
            cap.HasKey("Id");
            cap.Property(x => x.AllocationMode).HasColumnName("Capacity_AllocationMode");
            cap.Property(x => x.MaxConcurrentUsage).HasColumnName("Capacity_MaxConcurrentUsage");
            cap.Property(x => x.OverbookingAllowed).HasColumnName("Capacity_OverbookingAllowed");
        });

        builder.OwnsOne(e => e.SlotPolicy, sp =>
        {
            sp.WithOwner().HasForeignKey("Id");
            sp.HasKey("Id");
            sp.Property(x => x.SlotDurationMinutes).HasColumnName("SlotPolicy_SlotDurationMinutes");
            sp.Property(x => x.StartIncrementMinutes).HasColumnName("SlotPolicy_StartIncrementMinutes");
            sp.Property(x => x.TimeZoneId).HasColumnName("SlotPolicy_TimeZoneId").HasMaxLength(100);
            sp.Property(x => x.AllowMultiSlot).HasColumnName("SlotPolicy_AllowMultiSlot");
        });
    }
}

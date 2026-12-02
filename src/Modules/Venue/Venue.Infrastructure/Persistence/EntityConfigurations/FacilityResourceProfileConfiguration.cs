using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Venue.Domain.Entities;

namespace Venue.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class FacilityResourceProfileConfiguration
    : IEntityTypeConfiguration<FacilityResourceProfile>
{
    /// <summary>
    /// Configures the database schema, owned policies, and indexes for <see cref="FacilityResourceProfile"/>.
    /// </summary>
    /// <param name="builder">Entity type builder for <see cref="FacilityResourceProfile"/>.</param>
    public void Configure(EntityTypeBuilder<FacilityResourceProfile> builder)
    {
        builder.ToTable("FacilityResourceProfiles");
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.Code).IsRequired().HasMaxLength(50);
        // Code is unique within its owning facility, not tenant-wide.
        builder.HasIndex(e => new { e.FacilityId, e.Code }).IsUnique();

        builder.Property(e => e.Name).IsRequired().HasMaxLength(200);
        builder.Property(e => e.Description).HasMaxLength(1000);
        builder.Property(e => e.ResourceKindCode).IsRequired().HasMaxLength(50);

        builder
            .HasOne(e => e.Facility)
            .WithMany(f => f.ResourceProfiles)
            .HasForeignKey(e => e.FacilityId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.OwnsOne(
            e => e.OperatingPolicy,
            op =>
            {
                // Table-split 1:1 owned type: force its shadow FK/PK to alias the owner's own "Id"
                // column rather than a distinct "FacilityResourceProfileId" column — otherwise EF
                // treats them as two different primary keys on the same table.
                op.WithOwner().HasForeignKey("Id");
                op.HasKey("Id");
                op.Property(x => x.TimeZoneId)
                    .HasColumnName("OperatingPolicy_TimeZoneId")
                    .HasMaxLength(100);
                op.Property(x => x.Days).HasColumnName("OperatingPolicy_Days");
                op.Property(x => x.OpensAt).HasColumnName("OperatingPolicy_OpensAt");
                op.Property(x => x.ClosesAt).HasColumnName("OperatingPolicy_ClosesAt");
                op.Property(x => x.SetupBufferMinutes)
                    .HasColumnName("OperatingPolicy_SetupBufferMinutes");
                op.Property(x => x.CleanupBufferMinutes)
                    .HasColumnName("OperatingPolicy_CleanupBufferMinutes");
            }
        );

        builder.OwnsMany(
            e => e.UsageTypes,
            ut =>
            {
                ut.WithOwner().HasForeignKey("FacilityResourceProfileId");
                ut.Property<int>("Id");
                ut.HasKey("Id");
                ut.Property(x => x.Code).IsRequired().HasMaxLength(50);
                ut.Property(x => x.Label).IsRequired().HasMaxLength(200);
                ut.Property(x => x.SportId);
                ut.HasIndex("FacilityResourceProfileId", nameof(FacilityResourceUsageType.Code))
                    .IsUnique();
            }
        );

        builder.Property(e => e.RowVersion);
    }
}

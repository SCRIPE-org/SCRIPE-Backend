using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Hrms.Domain.Entities;

namespace Hrms.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class StaffAssignmentConfiguration : IEntityTypeConfiguration<StaffAssignment>
{
    public void Configure(EntityTypeBuilder<StaffAssignment> builder)
    {
        builder.HasKey(e => e.Id);

        // Tenant-scoped query index (global tenant filter runs on every read)
        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.StaffMemberId)
            .IsRequired()
            .HasMaxLength(100);
        builder.Property(e => e.OrganizationUnitId)
            .IsRequired()
            .HasMaxLength(100);
        builder.Property(e => e.AssignmentType)
            .IsRequired()
            .HasMaxLength(50);
        builder.Property(e => e.ValidFrom)
            .IsRequired();

    }
}

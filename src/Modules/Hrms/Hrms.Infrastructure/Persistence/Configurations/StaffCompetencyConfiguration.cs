using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Hrms.Domain.Entities;

namespace Hrms.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class StaffCompetencyConfiguration : IEntityTypeConfiguration<StaffCompetency>
{
    public void Configure(EntityTypeBuilder<StaffCompetency> builder)
    {
        builder.HasKey(e => e.Id);

        // Tenant-scoped query index (global tenant filter runs on every read)
        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.StaffMemberId)
            .IsRequired()
            .HasMaxLength(100);
        builder.Property(e => e.CompetencyName)
            .IsRequired()
            .HasMaxLength(200);
        builder.Property(e => e.Level)
            .IsRequired()
            .HasMaxLength(50);
    }
}

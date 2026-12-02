using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrganizationCore.Domain.Entities;

namespace OrganizationCore.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class DepartmentConfiguration : IEntityTypeConfiguration<Department>
{
    public void Configure(EntityTypeBuilder<Department> builder)
    {
        builder.HasKey(e => e.Id);

        // Tenant-scoped query index (global tenant filter runs on every read)
        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => new { e.TenantId, e.Code }).IsUnique();

        builder.Property(e => e.Code)
            .IsRequired()
            .HasMaxLength(50);
        builder.Property(e => e.Name)
            .IsRequired()
            .HasMaxLength(200);
        builder.Property(e => e.NameEn)
            .IsRequired()
            .HasMaxLength(200);
        builder.Property(e => e.NameAr)
            .IsRequired()
            .HasMaxLength(200);
        builder.Property(e => e.Description)
            .HasMaxLength(500);
        builder.Property(e => e.BranchId)
            .IsRequired();
        builder.HasOne(e => e.BranchNavigation)
            .WithMany()
            .HasForeignKey(e => e.BranchId)
            .OnDelete(DeleteBehavior.Restrict);
        builder
            .HasOne(e => e.ParentDepartmentNavigation)
            .WithMany()
            .HasForeignKey(e => e.ParentDepartmentId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

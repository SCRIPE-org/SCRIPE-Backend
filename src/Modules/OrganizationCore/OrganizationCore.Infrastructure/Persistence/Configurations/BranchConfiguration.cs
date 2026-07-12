using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrganizationCore.Domain.Entities;

namespace OrganizationCore.Infrastructure.Persistence.Configurations;

public class BranchConfiguration : IEntityTypeConfiguration<Branch>
{
    public void Configure(EntityTypeBuilder<Branch> builder)
    {
        builder.ToTable("Branches");
        builder.HasKey(e => e.Id);

        // Tenant-scoped query index (global tenant filter runs on every read)
        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.Name)
            .IsRequired()
            .HasMaxLength(200);
        builder.Property(e => e.BusinessUnitId)
            .IsRequired();
        builder.HasOne(e => e.BusinessUnitNavigation)
            .WithMany()
            .HasForeignKey(e => e.BusinessUnitId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(e => e.TimeZone)
            .HasMaxLength(64);
        
            }
}

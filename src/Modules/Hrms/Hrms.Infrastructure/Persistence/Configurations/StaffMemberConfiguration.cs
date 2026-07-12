using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Hrms.Domain.Entities;

namespace Hrms.Infrastructure.Persistence.Configurations;

public class StaffMemberConfiguration : IEntityTypeConfiguration<StaffMember>
{
    public void Configure(EntityTypeBuilder<StaffMember> builder)
    {
        builder.ToTable("StaffMembers");
        builder.HasKey(e => e.Id);

        // Tenant-scoped query index (global tenant filter runs on every read)
        builder.HasIndex(e => e.TenantId);

        
                builder.Property(e => e.FirstName)
            .IsRequired()
            .HasMaxLength(200);
        builder.Property(e => e.LastName)
            .IsRequired()
            .HasMaxLength(200);
        
        builder.Property(e => e.Email)
            .HasMaxLength(320);
        
                
        builder.Property(e => e.JobTitle)
            .HasMaxLength(200);
        
                
            }
}

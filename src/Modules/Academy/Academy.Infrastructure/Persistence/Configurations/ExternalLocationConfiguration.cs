using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Academy.Domain.Entities;

namespace Academy.Infrastructure.Persistence.Configurations;

public sealed class ExternalLocationConfiguration : IEntityTypeConfiguration<ExternalLocation>
{
    public void Configure(EntityTypeBuilder<ExternalLocation> builder)
    {
        builder.ToTable("ExternalLocations", "academy");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.NameEn).IsRequired().HasMaxLength(150);
        builder.Property(e => e.NameAr).IsRequired().HasMaxLength(150);
        builder.Property(e => e.Address).HasMaxLength(300);
        builder.Property(e => e.ContactName).HasMaxLength(150);
        builder.Property(e => e.ContactPhone).HasMaxLength(50);
        builder.Property(e => e.AvailabilityDisclaimer).IsRequired().HasMaxLength(250);
        builder.HasIndex(e => new { e.TenantId, e.BranchId });
    }
}

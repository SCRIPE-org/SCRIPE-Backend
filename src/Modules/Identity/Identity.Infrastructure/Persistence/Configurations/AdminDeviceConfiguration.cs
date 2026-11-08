using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration for AdminDevice records in the identity schema.
/// </summary>
public class AdminDeviceConfiguration : IEntityTypeConfiguration<AdminDevice>
{
    public void Configure(EntityTypeBuilder<AdminDevice> builder)
    {
        builder.ToTable("admin_devices", "identity");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.DeviceName).IsRequired().HasMaxLength(150);
        builder.Property(x => x.DeviceCategory).IsRequired().HasMaxLength(64);
        builder.Property(x => x.PlatformOs).HasMaxLength(100);
        builder.Property(x => x.HardwareFingerprint).IsRequired().HasMaxLength(128);
        builder.Property(x => x.OfflinePackagesJson).HasMaxLength(2000);

        builder.HasIndex(x => x.AdminId);
        builder.HasIndex(x => x.TenantId);

        builder
            .HasOne(x => x.Admin)
            .WithMany()
            .HasForeignKey(x => x.AdminId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

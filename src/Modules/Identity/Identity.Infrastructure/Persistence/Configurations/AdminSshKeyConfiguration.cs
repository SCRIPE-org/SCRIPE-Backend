using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration for AdminSshKey records in the identity schema.
/// </summary>
public class AdminSshKeyConfiguration : IEntityTypeConfiguration<AdminSshKey>
{
    public void Configure(EntityTypeBuilder<AdminSshKey> builder)
    {
        builder.ToTable("admin_ssh_keys", "identity");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Title).IsRequired().HasMaxLength(120);
        builder.Property(x => x.KeyType).IsRequired().HasMaxLength(32);
        builder.Property(x => x.PublicKeyMaterial).IsRequired().HasMaxLength(4000);
        builder.Property(x => x.FingerprintSha256).IsRequired().HasMaxLength(128);

        builder.HasIndex(x => x.AdminId);
        builder.HasIndex(x => x.TenantId);

        builder
            .HasOne(x => x.Admin)
            .WithMany()
            .HasForeignKey(x => x.AdminId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

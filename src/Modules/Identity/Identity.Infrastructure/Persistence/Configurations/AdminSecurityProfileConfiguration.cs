using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration for AdminSecurityProfile records in the identity schema.
/// </summary>
public class AdminSecurityProfileConfiguration : IEntityTypeConfiguration<UserSecurityProfile>
{
    /// <summary>
    /// Configures the <see cref="AdminSecurityProfile"/> entity mapping.
    /// </summary>
    public void Configure(EntityTypeBuilder<UserSecurityProfile> builder)
    {
        builder.ToTable("admin_security_profiles");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.AllowedCidrsJson).HasMaxLength(2000);
        builder.Property(x => x.SupportVerificationPin).HasMaxLength(16);
        builder.Property(x => x.RowVersion).HasMaxLength(16).IsConcurrencyToken();

        builder.HasIndex(x => x.AdminId).IsUnique();
        builder.HasIndex(x => x.TenantId);

        builder
            .HasOne(x => x.Admin)
            .WithOne()
            .HasForeignKey<UserSecurityProfile>(x => x.AdminId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

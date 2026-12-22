using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for RefreshToken records.
/// </summary>
public class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.HasKey(rt => rt.Id);

        builder.Property(rt => rt.UserId).HasColumnName("AdminId");
        builder.Property(rt => rt.Token).IsRequired().HasMaxLength(500);
        builder.Property(rt => rt.DeviceInfo).HasMaxLength(RefreshToken.MaxDeviceInfoLength);
        builder.Property(rt => rt.IpAddress).HasMaxLength(50);
        builder.Property(rt => rt.StaySignedIn).IsRequired();
        builder.Property(rt => rt.AbsoluteExpiresAt);
        builder.Property(rt => rt.ReplacedByToken).HasMaxLength(500);
        builder.Property(rt => rt.RevokedReason).HasMaxLength(200);

        builder.HasIndex(rt => rt.Token);
        builder.HasIndex(rt => rt.TenantId).HasDatabaseName("IX_refresh_tokens_tenant_id");
        builder.HasIndex(rt => rt.CustomerAccountId);
        builder.HasIndex(rt => rt.UserId);
        builder.HasIndex(rt => rt.ExpiresAt);

        builder
            .HasOne(rt => rt.CustomerAccount)
            .WithMany()
            .HasForeignKey(rt => rt.CustomerAccountId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(rt => rt.User)
            .WithMany()
            .HasForeignKey(rt => rt.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for OtpCode records.
/// </summary>
public class OtpCodeConfiguration : IEntityTypeConfiguration<OtpCode>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<OtpCode> builder)
    {
        builder.HasKey(o => o.Id);

        builder.Property(o => o.UserId).HasColumnName("AdminId");
        builder.Property(o => o.Code).IsRequired().HasMaxLength(10);

        builder.HasIndex(o => o.TenantId).HasDatabaseName("IX_otp_codes_tenant_id");
        builder.HasIndex(o => o.CustomerAccountId);
        builder.HasIndex(o => o.UserId);
        builder.HasIndex(o => o.ExpiresAt);

        builder
            .HasOne(o => o.CustomerAccount)
            .WithMany()
            .HasForeignKey(o => o.CustomerAccountId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(o => o.User)
            .WithMany()
            .HasForeignKey(o => o.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

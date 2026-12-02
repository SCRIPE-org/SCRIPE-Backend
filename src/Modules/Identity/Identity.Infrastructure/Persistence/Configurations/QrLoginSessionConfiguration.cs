using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for QrLoginSession records.
/// </summary>
public class QrLoginSessionConfiguration : IEntityTypeConfiguration<QrLoginSession>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<QrLoginSession> builder)
    {
        builder.HasKey(s => s.Id);

        builder.Property(s => s.SessionToken).IsRequired().HasMaxLength(200);
        builder.Property(s => s.InitiatorIp).HasMaxLength(50);
        builder
            .Property(s => s.InitiatorUserAgent)
            .HasMaxLength(QrLoginSession.MaxInitiatorUserAgentLength);
        builder.Property(s => s.AccessToken).HasMaxLength(2000);
        builder.Property(s => s.RefreshTokenValue).HasMaxLength(500);

        // Unique token for QR code scanning
        builder.HasIndex(s => s.SessionToken).IsUnique();

        // Index for polling (by ID + status)
        builder.HasIndex(s => s.Status);

        // Index for cleanup job (delete expired)
        builder.HasIndex(s => s.ExpiresAt);

        // Enum stored as integer
        builder.Property(s => s.Status).HasConversion<int>();

        builder
            .HasOne(s => s.ApprovedByAdmin)
            .WithMany()
            .HasForeignKey(s => s.ApprovedByAdminId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

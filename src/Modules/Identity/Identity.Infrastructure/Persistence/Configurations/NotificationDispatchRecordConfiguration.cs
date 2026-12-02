using Core.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework Core configuration for <see cref="NotificationDispatchRecord"/>
/// stored in the <c>identity</c> schema alongside <see cref="UserNotification"/> records.
/// </summary>
public sealed class NotificationDispatchRecordConfiguration
    : IEntityTypeConfiguration<NotificationDispatchRecord>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<NotificationDispatchRecord> builder)
    {
        builder.ToTable("NotificationDispatches");
        builder.HasKey(r => r.Id);

        builder.Property(r => r.ScopeTenantId).IsRequired();
        builder.Property(r => r.DispatchKey).IsRequired().HasMaxLength(200);
        builder.Property(r => r.TargetUserId).IsRequired();
        builder.Property(r => r.TargetType).HasConversion<string>().HasMaxLength(24);
        builder.Property(r => r.Category).HasConversion<string>().HasMaxLength(24);
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(24);
        builder.Property(r => r.InAppDispatched).IsRequired();
        builder.Property(r => r.EmailDispatched).IsRequired();
        builder.Property(r => r.AttemptCount).IsRequired();
        builder.Property(r => r.CreatedAtUtc).IsRequired();
        builder.Property(r => r.LastAttemptAtUtc).IsRequired();
        builder.Property(r => r.LastError).HasMaxLength(500);

        // Uses non-nullable ScopeTenantId so NULL-tenant dispatches have identical unique enforcement
        // semantics across SQL Server, PostgreSQL, and Oracle.
        builder
            .HasIndex(r => new
            {
                r.ScopeTenantId,
                r.DispatchKey,
                r.TargetUserId,
            })
            .IsUnique();

        builder.HasIndex(r => r.TenantId);
        builder.HasIndex(r => new { r.Status, r.LastAttemptAtUtc });
    }
}

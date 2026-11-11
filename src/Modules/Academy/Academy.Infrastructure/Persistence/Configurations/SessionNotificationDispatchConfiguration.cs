using Academy.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Academy.Infrastructure.Persistence.Configurations;

public sealed class SessionNotificationDispatchConfiguration : IEntityTypeConfiguration<SessionNotificationDispatch>
{
    public void Configure(EntityTypeBuilder<SessionNotificationDispatch> builder)
    {
        builder.ToTable("SessionNotificationDispatches");
        builder.Property(e => e.TenantId).IsRequired();
        builder.Property(e => e.NotificationType).IsRequired().HasMaxLength(50);
        builder.Property(e => e.RecipientRole).IsRequired().HasMaxLength(50);
        builder.Property(e => e.Locale).IsRequired().HasMaxLength(10);
        builder.Property(e => e.DispatchedAtUtc).IsRequired();
        builder.Property(e => e.ScheduleStartUtc).IsRequired();

        builder.HasIndex(e => new { e.TenantId, e.SessionId, e.NotificationType, e.TargetUserId, e.ScheduleStartUtc })
            .IsUnique();
        builder.HasIndex(e => new { e.TenantId, e.SessionId });
    }
}

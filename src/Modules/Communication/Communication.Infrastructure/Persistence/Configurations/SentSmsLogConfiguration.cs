using Communication.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Communication.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class SentSmsLogConfiguration : IEntityTypeConfiguration<SentSmsLog>
{
    public void Configure(EntityTypeBuilder<SentSmsLog> builder)
    {
        builder.HasKey(l => l.Id);

        builder.Property(l => l.PhoneNumber).IsRequired().HasMaxLength(50);
        builder.Property(l => l.Message).IsRequired().HasMaxLength(1000);
        builder.Property(l => l.CorrelationId).HasMaxLength(100);

        builder.HasIndex(l => l.TenantId);
        builder.HasIndex(l => l.SentAt);
    }
}

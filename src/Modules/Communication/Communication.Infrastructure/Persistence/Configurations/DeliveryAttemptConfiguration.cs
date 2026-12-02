using Communication.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Communication.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class DeliveryAttemptConfiguration : IEntityTypeConfiguration<DeliveryAttempt>
{
    public void Configure(EntityTypeBuilder<DeliveryAttempt> builder)
    {
        builder.HasKey(a => a.Id);

        builder.Property(a => a.ResultCode).HasMaxLength(50);

        builder
            .HasOne(a => a.SentEmailLog)
            .WithMany()
            .HasForeignKey(a => a.SentEmailLogId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

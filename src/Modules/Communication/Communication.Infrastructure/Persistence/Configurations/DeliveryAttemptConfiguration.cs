using Communication.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Communication.Infrastructure.Persistence.Configurations;

public class DeliveryAttemptConfiguration : IEntityTypeConfiguration<DeliveryAttempt>
{
    public void Configure(EntityTypeBuilder<DeliveryAttempt> builder)
    {
        builder.ToTable("DeliveryAttempts");
        builder.HasKey(a => a.Id);

        builder.Property(a => a.ResultCode).HasMaxLength(50);

        builder.HasOne(a => a.SentEmailLog)
            .WithMany()
            .HasForeignKey(a => a.SentEmailLogId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

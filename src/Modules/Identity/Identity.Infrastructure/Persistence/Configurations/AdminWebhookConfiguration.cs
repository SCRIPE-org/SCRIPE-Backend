using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration for AdminWebhook records in the identity schema.
/// </summary>
public class AdminWebhookConfiguration : IEntityTypeConfiguration<AdminWebhook>
{
    public void Configure(EntityTypeBuilder<AdminWebhook> builder)
    {
        builder.ToTable("admin_webhooks", "identity");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name).IsRequired().HasMaxLength(120);
        builder.Property(x => x.TargetUrl).IsRequired().HasMaxLength(500);
        builder.Property(x => x.SecretHash).IsRequired().HasMaxLength(128);
        builder.Property(x => x.SubscribedEventsJson).HasMaxLength(2000);

        builder.HasIndex(x => x.AdminId);
        builder.HasIndex(x => x.TenantId);

        builder
            .HasOne(x => x.Admin)
            .WithMany()
            .HasForeignKey(x => x.AdminId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

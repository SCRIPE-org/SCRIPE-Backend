
using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>EF Core configuration for the <see cref="LeadCommunicationLog"/> table.</summary>
/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class LeadCommunicationLogConfiguration : IEntityTypeConfiguration<LeadCommunicationLog>
{
    public void Configure(EntityTypeBuilder<LeadCommunicationLog> builder)
    {
        builder.HasKey(x => x.Id);

        // â”€â”€ Email Content â”€â”€
        builder.Property(x => x.Subject).HasMaxLength(500).IsRequired();

        // BodyHtml: unbounded (full branded HTML); no max-length constraint
        builder.Property(x => x.BodyHtml).HasMaxLength(100000).IsRequired();

        builder.Property(x => x.BodyText).HasMaxLength(8000);

        // â”€â”€ Sender â”€â”€
        builder.Property(x => x.SentByAdminName).HasMaxLength(200).IsRequired();

        // â”€â”€ Recipient â”€â”€
        builder.Property(x => x.RecipientEmail).HasMaxLength(200).IsRequired();

        builder.Property(x => x.RecipientName).HasMaxLength(200).IsRequired();

        // â”€â”€ Delivery â”€â”€
        builder.Property(x => x.ErrorMessage)
            .HasMaxLength(2000);

        // â”€â”€ Template â”€â”€
        builder.Property(x => x.TemplateKey)
            .HasMaxLength(100);

        // â”€â”€ FK â†’ PlatformLeads (restrict: audit log must be retained independently) â”€â”€
        builder.HasOne(x => x.Lead)
               .WithMany()
               .HasForeignKey(x => x.LeadId)
               .OnDelete(DeleteBehavior.Restrict);

        // â”€â”€ Indexes â”€â”€
        builder.HasIndex(x => x.LeadId);
        builder.HasIndex(x => x.SentAt);
        builder.HasIndex(x => x.SentByAdminId);
    }
}

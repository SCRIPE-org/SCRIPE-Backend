
using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>EF Core configuration for the <see cref="LeadCommunicationLog"/> table.</summary>
public class LeadCommunicationLogConfiguration : IEntityTypeConfiguration<LeadCommunicationLog>
{
    public void Configure(EntityTypeBuilder<LeadCommunicationLog> builder)
    {
        builder.ToTable("LeadCommunicationLogs");

        builder.HasKey(x => x.Id);

        // ── Email Content ──
        builder.Property(x => x.Subject)
            .HasMaxLength(500)
            .IsRequired();

        // BodyHtml: unbounded (full branded HTML); no max-length constraint
        builder.Property(x => x.BodyHtml)
            .IsRequired();

        builder.Property(x => x.BodyText)
            .HasMaxLength(8000);

        // ── Sender ──
        builder.Property(x => x.SentByAdminName)
            .HasMaxLength(200)
            .IsRequired();

        // ── Recipient ──
        builder.Property(x => x.RecipientEmail)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(x => x.RecipientName)
            .HasMaxLength(200)
            .IsRequired();

        // ── Delivery ──
        builder.Property(x => x.ErrorMessage)
            .HasMaxLength(2000);

        // ── Template ──
        builder.Property(x => x.TemplateKey)
            .HasMaxLength(100);

        // ── FK → PlatformLeads (restrict: audit log must be retained independently) ──
        builder.HasOne(x => x.Lead)
               .WithMany()
               .HasForeignKey(x => x.LeadId)
               .OnDelete(DeleteBehavior.Restrict);

        // ── Indexes ──
        builder.HasIndex(x => x.LeadId);
        builder.HasIndex(x => x.SentAt);
        builder.HasIndex(x => x.SentByAdminId);
    }
}

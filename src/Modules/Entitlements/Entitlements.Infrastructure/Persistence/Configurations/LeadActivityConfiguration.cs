
using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>EF Core configuration for the <see cref="LeadActivity"/> table.</summary>
/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class LeadActivityConfiguration : IEntityTypeConfiguration<LeadActivity>
{
    public void Configure(EntityTypeBuilder<LeadActivity> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Summary).HasMaxLength(500).IsRequired();
        builder.Property(x => x.Note).HasMaxLength(4000);
        builder.Property(x => x.ActorAdminId).HasMaxLength(200);
        builder.Property(x => x.ActorName).HasMaxLength(200);

        // Enum stored as int
        builder.Property(x => x.Type).IsRequired();

        // Timestamp index for fast timeline queries
        builder.HasIndex(x => new { x.LeadId, x.OccurredAt });

        // FK â†’ PlatformLeads (restrict â€” activity rows must not cascade-delete)
        builder.HasOne(x => x.Lead)
               .WithMany()
               .HasForeignKey(x => x.LeadId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}

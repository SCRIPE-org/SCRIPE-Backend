using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkManagement.Domain.Entities;

namespace WorkManagement.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class WorkItemConfiguration : IEntityTypeConfiguration<WorkItem>
{
    public void Configure(EntityTypeBuilder<WorkItem> builder)
    {
        builder.HasKey(e => e.Id);

        // Tenant-scoped query index (global tenant filter runs on every read).
        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.Title)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(e => e.Description)
            .HasMaxLength(2000);

        builder.Property(e => e.Status)
            .IsRequired();

        builder.Property(e => e.Priority)
            .IsRequired();

        builder.Property(e => e.OwnerEntityTypeKey)
            .HasMaxLength(100);

        // Owner lookups (list-by-host-entity) are the primary secondary access path.
        builder.HasIndex(e => new { e.OwnerEntityTypeKey, e.OwnerEntityId });

        // WorkItems have no natural unique key (many tasks per owner), so no unique index.
    }
}

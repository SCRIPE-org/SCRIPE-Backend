using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Contacts.Domain.Entities;

namespace Contacts.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class MergeCandidateConfiguration : IEntityTypeConfiguration<ContactMergeCandidate>
{
    public void Configure(EntityTypeBuilder<ContactMergeCandidate> builder)
    {
        builder.HasKey(e => e.Id);

        // Tenant-scoped query index (global tenant filter runs on every read)
        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.PrimaryContactId).IsRequired();
        builder
            .HasOne(e => e.PrimaryContactNavigation)
            .WithMany()
            .HasForeignKey(e => e.PrimaryContactId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(e => e.DuplicateContactId).IsRequired();
        builder
            .HasOne(e => e.DuplicateContactNavigation)
            .WithMany()
            .HasForeignKey(e => e.DuplicateContactId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(e => e.Status).IsRequired();
        builder.Property(e => e.MatchScore).IsRequired().HasPrecision(18, 2);

        builder.Property(e => e.Reason).HasMaxLength(500);
    }
}

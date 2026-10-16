using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PartyKernel.Domain.Entities;

namespace PartyKernel.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class MergeCandidateConfiguration : IEntityTypeConfiguration<MergeCandidate>
{
    public void Configure(EntityTypeBuilder<MergeCandidate> builder)
    {
        builder.HasKey(e => e.Id);

        // Tenant-scoped query index (global tenant filter runs on every read)
        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.PrimaryPartyId)
            .IsRequired();
        builder.HasOne(e => e.PrimaryPartyNavigation)
            .WithMany()
            .HasForeignKey(e => e.PrimaryPartyId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(e => e.DuplicatePartyId)
            .IsRequired();
        builder.HasOne(e => e.DuplicatePartyNavigation)
            .WithMany()
            .HasForeignKey(e => e.DuplicatePartyId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(e => e.Status)
            .IsRequired();
        builder.Property(e => e.MatchScore)
            .IsRequired()
            .HasPrecision(18, 2);

        builder.Property(e => e.Reason)
            .HasMaxLength(500);

    }
}

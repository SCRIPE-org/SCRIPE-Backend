using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrganizationCore.Domain.Entities;

namespace OrganizationCore.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class BranchConfiguration : IEntityTypeConfiguration<Branch>
{
    public void Configure(EntityTypeBuilder<Branch> builder)
    {
        builder.HasKey(e => e.Id);

        // Branch became an AggregateRoot so it can raise EntityDeletedEvent. DomainEvents is
        // behaviour, not state -- without this Ignore, EF would try to map the collection and fail
        // the model build. Same line as PersonProfileConfiguration.
        builder.Ignore(e => e.DomainEvents);

        // Tenant-scoped query index (global tenant filter runs on every read)
        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.Name).IsRequired().HasMaxLength(200);
        builder.Property(e => e.NormalizedSearchName).HasMaxLength(256);
        builder.HasIndex(e => new
        {
            e.TenantId,
            e.SearchProfileVersion,
            e.NormalizedSearchName,
        });
        builder.Property<int?>("CandidateIndexVersion");
        builder.HasIndex("TenantId", "CandidateIndexVersion");
        builder.Property(e => e.BusinessUnitId).IsRequired();
        builder
            .HasOne(e => e.BusinessUnitNavigation)
            .WithMany()
            .HasForeignKey(e => e.BusinessUnitId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(e => e.TimeZone).HasMaxLength(64);
    }
}

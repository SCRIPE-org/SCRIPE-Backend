using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrganizationCore.Domain.Entities;

namespace OrganizationCore.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class TeamConfiguration : IEntityTypeConfiguration<Team>
{
    public void Configure(EntityTypeBuilder<Team> builder)
    {
        builder.HasKey(e => e.Id);

        // Team became an AggregateRoot so it can raise EntityDeletedEvent. DomainEvents is
        // behaviour, not state -- without this Ignore, EF would try to map the collection and fail
        // the model build. Same line as PartyPersonConfiguration.
        builder.Ignore(e => e.DomainEvents);

        // Tenant-scoped query index (global tenant filter runs on every read)
        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.Name)
            .IsRequired()
            .HasMaxLength(200);
        builder.Property(e => e.DepartmentId)
            .IsRequired();
        builder.HasOne(e => e.DepartmentNavigation)
            .WithMany()
            .HasForeignKey(e => e.DepartmentId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

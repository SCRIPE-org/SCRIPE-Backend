using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrganizationCore.Domain.Entities;

namespace OrganizationCore.Infrastructure.Persistence.Configurations;

/// <summary>
/// Provider-agnostic EF Core configuration for <see cref="TeamMembership"/>.
/// </summary>
public sealed class TeamMembershipConfiguration : IEntityTypeConfiguration<TeamMembership>
{
    public void Configure(EntityTypeBuilder<TeamMembership> builder)
    {
        builder.HasKey(e => e.Id);
        builder.Ignore(e => e.DomainEvents);

        builder.Property(e => e.TenantId).IsRequired();
        builder.Property(e => e.TeamId).IsRequired();
        builder.Property(e => e.AdminId).IsRequired();
        builder.Property(e => e.ValidFromUtc).IsRequired();

        builder.HasIndex(e => new { e.TenantId, e.AdminId });
        builder.HasIndex(e => new { e.TenantId, e.TeamId });
        builder
            .HasIndex(e => new
            {
                e.TenantId,
                e.AdminId,
                e.IsActive,
            })
            .HasDatabaseName("IX_ORG_TM_TEN_ADM_ACT");
        builder
            .HasIndex(e => new
            {
                e.TenantId,
                e.TeamId,
                e.IsActive,
            })
            .HasDatabaseName("IX_ORG_TM_TEN_TM_ACT");
        builder
            .HasIndex(e => new
            {
                e.TenantId,
                e.TeamId,
                e.AdminId,
            })
            .IsUnique();
        builder.HasIndex(e => e.IsDeleted);

        builder
            .HasOne(e => e.TeamNavigation)
            .WithMany()
            .HasForeignKey(e => e.TeamId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

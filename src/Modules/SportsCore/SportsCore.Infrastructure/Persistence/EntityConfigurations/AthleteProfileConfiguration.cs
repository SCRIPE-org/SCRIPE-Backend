using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SportsCore.Domain.Entities;

namespace SportsCore.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// EF Core configuration for <see cref="AthleteProfile"/> (<c>sportscore.AthleteProfiles</c>).
/// </summary>
public sealed class AthleteProfileConfiguration : IEntityTypeConfiguration<AthleteProfile>
{
    /// <summary>
    /// Configures table mapping, keys, and tenant-contact uniqueness.
    /// </summary>
    public void Configure(EntityTypeBuilder<AthleteProfile> builder)
    {
        builder.ToTable("AthleteProfiles");
        builder.HasKey(e => e.Id);
        builder.HasIndex(e => new { e.TenantId, e.ContactId }).IsUnique();
    }
}

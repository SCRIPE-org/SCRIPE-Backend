using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SportsCore.Domain.Entities;

namespace SportsCore.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// EF Core configuration for <see cref="Discipline"/> (<c>sportscore.Disciplines</c>).
/// </summary>
public sealed class DisciplineConfiguration : IEntityTypeConfiguration<Discipline>
{
    /// <summary>
    /// Configures table mapping, keys, property bounds, and unique composite index.
    /// </summary>
    public void Configure(EntityTypeBuilder<Discipline> builder)
    {
        builder.ToTable("Disciplines");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Code).IsRequired().HasMaxLength(50);
        builder.Property(e => e.NameEn).IsRequired().HasMaxLength(150);
        builder.Property(e => e.NameAr).IsRequired().HasMaxLength(150);
        builder.HasIndex(e => new { e.SportId, e.Code }).IsUnique();
    }
}

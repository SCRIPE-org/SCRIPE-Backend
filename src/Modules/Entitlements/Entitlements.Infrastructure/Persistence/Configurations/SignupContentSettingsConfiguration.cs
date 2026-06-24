using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for SignupContentSettings records.
/// </summary>
public class SignupContentSettingsConfiguration : IEntityTypeConfiguration<SignupContentSettings>
{
    public void Configure(EntityTypeBuilder<SignupContentSettings> builder)
    {
        builder.ToTable("SignupContentSettings");
        builder.HasKey(s => s.Id);

        builder.Property(s => s.Key).IsRequired().HasMaxLength(50);
        builder.Property(s => s.ContentMode).IsRequired().HasMaxLength(20);

        builder.HasIndex(s => s.Key).IsUnique();
    }
}

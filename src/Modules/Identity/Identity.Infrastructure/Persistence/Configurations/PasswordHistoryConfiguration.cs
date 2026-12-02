using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining schema, constraints, and indexes for <see cref="PasswordHistory"/>.
/// </summary>
public class PasswordHistoryConfiguration : IEntityTypeConfiguration<PasswordHistory>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<PasswordHistory> builder)
    {
        builder.HasKey(h => h.Id);

        builder.Property(h => h.PrincipalType).IsRequired();
        builder.Property(h => h.PrincipalId).IsRequired();
        builder.Property(h => h.PasswordHash).IsRequired().HasMaxLength(200);
        builder.Property(h => h.RecordedAtUtc).IsRequired();

        builder
            .HasIndex(h => new
            {
                h.PrincipalType,
                h.PrincipalId,
                h.RecordedAtUtc,
            })
            .HasDatabaseName("IX_PwdHist_Principal_RecAt");
    }
}

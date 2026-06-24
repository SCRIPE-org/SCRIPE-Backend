using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for SignupSession records.
/// </summary>
public class SignupSessionConfiguration : IEntityTypeConfiguration<SignupSession>
{
    public void Configure(EntityTypeBuilder<SignupSession> builder)
    {
        builder.ToTable("SignupSessions");
        builder.HasKey(s => s.Id);

        // ── Ref: unique, indexed — used for all session lookups ──
        builder.Property(s => s.Ref).IsRequired().HasMaxLength(128);
        builder.HasIndex(s => s.Ref).IsUnique();

        // ── Email ──
        builder.Property(s => s.Email).IsRequired().HasMaxLength(256);

        // ── Locale ──
        builder.Property(s => s.DefaultLocale).IsRequired().HasMaxLength(10);

        // ── Stripe session ID — webhook guard + resume ──
        builder.Property(s => s.ActiveCheckoutSessionId).HasMaxLength(255);
        builder.HasIndex(s => s.ActiveCheckoutSessionId);

        // ── Status + expiry — cleanup job query ──
        builder.HasIndex(s => new { s.Status, s.ExpiresAt });

        // ── TenantId — orphan-tenant reaper query ──
        builder.HasIndex(s => s.TenantId);

        // ── RowVersion — optimistic concurrency for CAS transitions (G9) ──
        builder.Property(s => s.RowVersion).IsRowVersion().IsConcurrencyToken();

        // ── CreatedAt — default to UTC now ──
        builder.Property(s => s.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
    }
}

using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for PendingSignupSession records.
/// </summary>
public class PendingSignupSessionConfiguration : IEntityTypeConfiguration<PendingSignupSession>
{
    public void Configure(EntityTypeBuilder<PendingSignupSession> builder)
    {
        builder.HasKey(s => s.Id);

        builder.Property(s => s.SessionId).IsRequired().HasMaxLength(200);
        builder
            .Property(s => s.PaymentGateway)
            .IsRequired()
            .HasMaxLength(40)
            .HasDefaultValue("Stripe");
        builder.Property(s => s.EditionId).IsRequired().HasMaxLength(200);
        builder.Property(s => s.BillingCycle).IsRequired().HasMaxLength(20);
        builder.Property(s => s.Currency).IsRequired().HasMaxLength(10);
        builder.Property(s => s.ContactEmail).IsRequired().HasMaxLength(256);
        builder.Property(s => s.CompanyName).HasMaxLength(200);
        builder.Property(s => s.Status).IsRequired().HasMaxLength(20);
        builder.Property(s => s.TenantId).HasMaxLength(200);
        builder.Property(s => s.StripePaymentIntentId).HasMaxLength(200);

        builder.HasIndex(s => s.SessionId);
        builder.HasIndex(s => s.ContactEmail);
        builder.HasIndex(s => s.IsDeleted);
        builder.HasIndex(s => new
        {
            s.Status,
            s.ExpiresAt,
            s.IsDeleted,
        });
        builder.HasIndex(s => new
        {
            s.Status,
            s.ModifiedAt,
            s.CreatedAt,
        });
    }
}

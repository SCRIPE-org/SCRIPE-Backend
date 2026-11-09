using CustomFields.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CustomFields.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public sealed class FieldVisibilityRuleConfiguration : IEntityTypeConfiguration<FieldVisibilityRule>
{
    public void Configure(EntityTypeBuilder<FieldVisibilityRule> builder)
    {
        builder.HasKey(r => r.Id);

        builder.Property(r => r.RuleType).IsRequired();
        builder.Property(r => r.ExpressionJson).IsRequired();
        // Deliberately no HasMaxLength on ExpressionJson -- unbounded text, same reasoning as FieldVersion.ConfigJson.

        builder.Property(r => r.ConcurrencyStamp).IsConcurrencyToken();

        builder
            .HasOne(r => r.FieldVersionNavigation)
            .WithMany()
            .HasForeignKey(r => r.FieldVersionId)
            .OnDelete(DeleteBehavior.Cascade)
            .IsRequired();

        builder.HasIndex(r => r.TenantId);
        builder.HasIndex(r => new { r.FieldVersionId, r.Priority });
    }
}

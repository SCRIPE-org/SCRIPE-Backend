using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Plugins.Domain.Entities;

namespace Plugins.Infrastructure.Persistence.EntityConfigurations;

/// <summary>EF Core configuration for the PluginWebhookSubscription entity. Configures callback URL, event type, and secret constraints.</summary>
/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class PluginWebhookSubscriptionConfiguration
    : IEntityTypeConfiguration<PluginWebhookSubscription>
{
    public void Configure(EntityTypeBuilder<PluginWebhookSubscription> builder)
    {
        builder.Property(x => x.EventType).HasMaxLength(200).IsRequired();
        builder.Property(x => x.CallbackUrl).HasMaxLength(500).IsRequired();

        builder.HasIndex(x => new { x.PluginInstallationId, x.EventType });
        builder.HasIndex(x => x.TenantId);
    }
}

using Core.Domain.Abstractions;
using Marketplace.Domain.Entities;

namespace Marketplace.Application.Tests.Persistence;

public sealed class MarketplaceAuditRedactionMetadataTests
{
    [Fact]
    public void Developer_support_and_payout_identifiers_are_redacted_from_audit_payloads()
    {
        AssertRedacted(nameof(DeveloperProfile.SupportEmail));
        AssertRedacted(nameof(DeveloperProfile.StripeConnectAccountId));
        AssertRedacted<DeveloperPayout>(nameof(DeveloperPayout.StripeTransferId));
        AssertRedacted<AppReview>(nameof(AppReview.Title));
        AssertRedacted<AppReview>(nameof(AppReview.Content));
        AssertRedacted<AppReviewReply>(nameof(AppReviewReply.Content));
    }

    [Fact]
    public void Tenant_scoped_marketplace_entities_implement_ITenantAwareEntity()
    {
        Assert.True(typeof(ITenantAwareEntity).IsAssignableFrom(typeof(DeveloperProfile)));
        Assert.True(typeof(ITenantAwareEntity).IsAssignableFrom(typeof(AppPurchase)));
        Assert.True(typeof(ITenantAwareEntity).IsAssignableFrom(typeof(AppReview)));

        var tenantId = Guid.NewGuid();
        var profile = new DeveloperProfile();
        ((ITenantAwareEntity)profile).TenantId = tenantId;
        Assert.Equal(tenantId, profile.TenantId);
        Assert.Throws<ArgumentException>(() => ((ITenantAwareEntity)profile).TenantId = null);
        Assert.Throws<ArgumentException>(() => ((ITenantAwareEntity)profile).TenantId = Guid.Empty);
    }

    private static void AssertRedacted(string propertyName)
    {
        var property = typeof(DeveloperProfile).GetProperty(propertyName);
        Assert.NotNull(property);
        Assert.True(
            property!.IsDefined(typeof(AuditRedactedAttribute), true),
            $"DeveloperProfile.{propertyName}"
        );
    }

    private static void AssertRedacted<T>(string propertyName)
    {
        var property = typeof(T).GetProperty(propertyName);
        Assert.NotNull(property);
        Assert.True(
            property!.IsDefined(typeof(AuditRedactedAttribute), true),
            $"{typeof(T).Name}.{propertyName}"
        );
    }
}

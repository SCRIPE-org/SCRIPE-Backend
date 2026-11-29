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
        AssertRedacted<AppReview>(nameof(AppReview.Title));
        AssertRedacted<AppReview>(nameof(AppReview.Content));
        AssertRedacted<AppReviewReply>(nameof(AppReviewReply.Content));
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

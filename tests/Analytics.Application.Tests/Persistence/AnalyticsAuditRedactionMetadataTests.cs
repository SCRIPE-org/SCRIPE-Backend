using Analytics.Domain.Entities;
using Core.Domain.Abstractions;

namespace Analytics.Application.Tests.Persistence;

public sealed class AnalyticsAuditRedactionMetadataTests
{
    [Fact]
    public void Event_payload_is_redacted_from_entity_change_audit()
    {
        var property = typeof(AnalyticsEvent).GetProperty(nameof(AnalyticsEvent.PayloadJson));
        Assert.NotNull(property);
        Assert.True(property!.IsDefined(typeof(AuditRedactedAttribute), inherit: true));
    }
}

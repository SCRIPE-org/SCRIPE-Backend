using Communication.Domain.Entities;
using Core.Domain.Abstractions;

namespace Communication.Application.Tests.Persistence;

public sealed class CommunicationAuditRedactionMetadataTests
{
    [Fact]
    public void Message_content_and_delivery_diagnostics_are_redacted_from_audit_payloads()
    {
        AssertRedacted<SentSmsLog>(nameof(SentSmsLog.PhoneNumber));
        AssertRedacted<SentSmsLog>(nameof(SentSmsLog.Message));
        AssertRedacted<SentSmsLog>(nameof(SentSmsLog.FailureReason));
        AssertRedacted<DeliveryAttempt>(nameof(DeliveryAttempt.ResultMessage));
        AssertRedacted<MessageTemplateVersion>(nameof(MessageTemplateVersion.Subject));
        AssertRedacted<MessageTemplateVersion>(nameof(MessageTemplateVersion.BodyHtml));
        AssertRedacted<MessageTemplateVersion>(nameof(MessageTemplateVersion.BodyText));
        AssertRedacted<ChannelConfiguration>(nameof(ChannelConfiguration.ConfigurationJson));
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

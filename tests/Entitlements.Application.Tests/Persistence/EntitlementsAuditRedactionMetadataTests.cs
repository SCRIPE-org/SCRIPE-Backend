using Core.Domain.Abstractions;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Tests.Persistence;

public sealed class EntitlementsAuditRedactionMetadataTests
{
    [Fact]
    public void Contact_and_payment_secrets_are_redacted_from_audit_payloads()
    {
        AssertRedacted<AnalyticsReportPreference>(nameof(AnalyticsReportPreference.Email));
        AssertRedacted<PlatformLead>(nameof(PlatformLead.ContactName));
        AssertRedacted<PlatformLead>(nameof(PlatformLead.Email));
        AssertRedacted<PlatformLead>(nameof(PlatformLead.Phone));
        AssertRedacted<PlatformLead>(nameof(PlatformLead.Message));
        AssertRedacted<PlatformLead>(nameof(PlatformLead.ConvertedToTenantId));
        AssertRedacted<PlatformLead>(nameof(PlatformLead.Notes));
        AssertRedacted<DunningNotification>(nameof(DunningNotification.SentToEmail));
        AssertRedacted<TrialNotification>(nameof(TrialNotification.SentToEmail));
        AssertRedacted<LeadCommunicationLog>(nameof(LeadCommunicationLog.BodyHtml));
        AssertRedacted<LeadCommunicationLog>(nameof(LeadCommunicationLog.BodyText));
        AssertRedacted<LeadCommunicationLog>(nameof(LeadCommunicationLog.RecipientEmail));
        AssertRedacted<LeadCommunicationLog>(nameof(LeadCommunicationLog.ErrorMessage));
        AssertRedacted<TenantPaymentGateway>(nameof(TenantPaymentGateway.EncryptedApiKey));
        AssertRedacted<TenantPaymentGateway>(nameof(TenantPaymentGateway.EncryptedSecretKey));
        AssertRedacted<TenantPaymentGateway>(nameof(TenantPaymentGateway.EncryptedWebhookSecret));
        AssertRedacted<PaymobEventLog>(nameof(PaymobEventLog.ErrorMessage));
        AssertRedacted<StripeEventLog>(nameof(StripeEventLog.ErrorMessage));
        AssertRedacted<PendingSignupSession>(nameof(PendingSignupSession.SessionId));
        AssertRedacted<PendingSignupSession>(nameof(PendingSignupSession.ContactEmail));
        AssertRedacted<PendingSignupSession>(nameof(PendingSignupSession.CompanyName));
        AssertRedacted<PendingSignupSession>(nameof(PendingSignupSession.TenantId));
        AssertRedacted<PendingSignupSession>(nameof(PendingSignupSession.StripePaymentIntentId));
        AssertRedacted<OperationalAlert>(nameof(OperationalAlert.Detail));
        AssertRedacted<OperationalAlert>(nameof(OperationalAlert.RecommendedAction));
        AssertRedacted<OperationalAlert>(nameof(OperationalAlert.PayloadJson));
        AssertRedacted<OperationalAlert>(nameof(OperationalAlert.ResolvedBy));
        AssertRedacted<EditionVersion>(nameof(EditionVersion.ChangeNotes));
        AssertRedacted<TenantPlanVersion>(nameof(TenantPlanVersion.ChangeNotes));
    }

    private static void AssertRedacted<T>(string propertyName)
    {
        var property = typeof(T).GetProperty(propertyName);
        Assert.NotNull(property);
        Assert.True(property!.IsDefined(typeof(AuditRedactedAttribute), true), $"{typeof(T).Name}.{propertyName}");
    }
}

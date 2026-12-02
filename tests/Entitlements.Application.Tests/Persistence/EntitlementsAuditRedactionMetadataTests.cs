using Core.Domain.Abstractions;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Tests.Persistence;

public sealed class EntitlementsAuditRedactionMetadataTests
{
    [Fact]
    public void Contact_and_payment_secrets_are_redacted_from_audit_payloads()
    {
        AssertRedacted<AnalyticsReportPreference>(nameof(AnalyticsReportPreference.Email));
        AssertRedacted<DunningNotification>(nameof(DunningNotification.SentToEmail));
        AssertRedacted<TrialNotification>(nameof(TrialNotification.SentToEmail));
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
        Assert.True(
            property!.IsDefined(typeof(AuditRedactedAttribute), true),
            $"{typeof(T).Name}.{propertyName}"
        );
    }
}

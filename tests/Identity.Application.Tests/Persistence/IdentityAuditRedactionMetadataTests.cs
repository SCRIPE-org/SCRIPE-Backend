using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Application.Tests.Persistence;

public sealed class IdentityAuditRedactionMetadataTests
{
    [Fact]
    public void CustomerAccount_personal_and_authentication_values_are_marked_for_audit_redaction()
    {
        AssertRedacted<CustomerAccount>(nameof(CustomerAccount.FirstName));
        AssertRedacted<CustomerAccount>(nameof(CustomerAccount.LastName));
        AssertRedacted<CustomerAccount>(nameof(CustomerAccount.MiddleName));
        AssertRedacted<CustomerAccount>(nameof(CustomerAccount.BirthDate));
        AssertRedacted<CustomerAccount>(nameof(CustomerAccount.Email));
        AssertRedacted<CustomerAccount>(nameof(CustomerAccount.NationalId));
        AssertRedacted<CustomerAccount>(nameof(CustomerAccount.PhoneNumber));
        AssertRedacted<CustomerAccount>(nameof(CustomerAccount.Username));
        AssertRedacted<CustomerAccount>(nameof(CustomerAccount.PasswordHash));
        AssertRedacted<CustomerAccount>(nameof(CustomerAccount.TwoFactorSecret));
        AssertRedacted<CustomerAccount>(nameof(CustomerAccount.BackupCodesJson));
        AssertRedacted<CustomerAccount>(nameof(CustomerAccount.LastTwoFactorCodeUsed));
    }

    [Fact]
    public void User_personal_and_authentication_values_are_marked_for_audit_redaction()
    {
        AssertRedacted<global::Identity.Domain.Entities.User>(nameof(global::Identity.Domain.Entities.User.FirstName));
        AssertRedacted<global::Identity.Domain.Entities.User>(nameof(global::Identity.Domain.Entities.User.LastName));
        AssertRedacted<global::Identity.Domain.Entities.User>(nameof(global::Identity.Domain.Entities.User.PhoneNumber));
        AssertRedacted<global::Identity.Domain.Entities.User>(nameof(global::Identity.Domain.Entities.User.Email));
        AssertRedacted<global::Identity.Domain.Entities.User>(nameof(global::Identity.Domain.Entities.User.Username));
        AssertRedacted<global::Identity.Domain.Entities.User>(nameof(global::Identity.Domain.Entities.User.PasswordHash));
        AssertRedacted<global::Identity.Domain.Entities.User>(nameof(global::Identity.Domain.Entities.User.AccountSetupTokenHash));
        AssertRedacted<global::Identity.Domain.Entities.User>(nameof(global::Identity.Domain.Entities.User.MagicLinkTokenHash));
        AssertRedacted<global::Identity.Domain.Entities.User>(nameof(global::Identity.Domain.Entities.User.PasswordResetTokenHash));
        AssertRedacted<global::Identity.Domain.Entities.User>(nameof(global::Identity.Domain.Entities.User.TwoFactorSecret));
        AssertRedacted<global::Identity.Domain.Entities.User>(nameof(global::Identity.Domain.Entities.User.BackupCodesJson));
        AssertRedacted<global::Identity.Domain.Entities.User>(nameof(global::Identity.Domain.Entities.User.LastTwoFactorCodeUsed));
    }

    [Fact]
    public void Identity_session_and_provider_secrets_are_marked_for_audit_redaction()
    {
        AssertRedacted<RefreshToken>(nameof(RefreshToken.Token));
        AssertRedacted<RefreshToken>(nameof(RefreshToken.ReplacedByToken));
        AssertRedacted<RefreshToken>(nameof(RefreshToken.DeviceInfo));
        AssertRedacted<RefreshToken>(nameof(RefreshToken.IpAddress));
        AssertRedacted<OtpCode>(nameof(OtpCode.Code));
        AssertRedacted<OtpCode>(nameof(OtpCode.Email));
        AssertRedacted<QrLoginSession>(nameof(QrLoginSession.SessionToken));
        AssertRedacted<QrLoginSession>(nameof(QrLoginSession.InitiatorIp));
        AssertRedacted<QrLoginSession>(nameof(QrLoginSession.InitiatorUserAgent));
        AssertRedacted<QrLoginSession>(nameof(QrLoginSession.AccessToken));
        AssertRedacted<QrLoginSession>(nameof(QrLoginSession.RefreshTokenValue));
        AssertRedacted<DeviceRegistration>(nameof(DeviceRegistration.DeviceIdentifier));
        AssertRedacted<DeviceRegistration>(nameof(DeviceRegistration.DeviceName));
        AssertRedacted<DeviceRegistration>(nameof(DeviceRegistration.PushToken));
        AssertRedacted<ExternalLogin>(nameof(ExternalLogin.ProviderKey));
        AssertRedacted<ExternalLogin>(nameof(ExternalLogin.Email));
        AssertRedacted<ExternalLogin>(nameof(ExternalLogin.DisplayName));
        AssertRedacted<IdentityProvider>(nameof(IdentityProvider.ClientSecretEncrypted));
        AssertRedacted<IdentityProvider>(nameof(IdentityProvider.SamlCertificate));
        AssertRedacted<OAuthApplication>(nameof(OAuthApplication.ClientSecretHash));
        AssertRedacted<OAuthApplication>(nameof(OAuthApplication.SamlSpCertificate));
        AssertRedacted<TenantDomain>(nameof(TenantDomain.VerificationToken));
        AssertRedacted<UserPasskey>(nameof(UserPasskey.CredentialId));
        AssertRedacted<UserPasskey>(nameof(UserPasskey.PublicKey));
        AssertRedacted<WebAuthnChallenge>(nameof(WebAuthnChallenge.Challenge));
        AssertRedacted<Tenant>(nameof(Tenant.Address));
    }

    private static void AssertRedacted<T>(string propertyName)
    {
        var property = typeof(T).GetProperty(propertyName);
        Assert.NotNull(property);
        Assert.True(
            property!.IsDefined(typeof(AuditRedactedAttribute), inherit: true),
            $"{typeof(T).Name}.{propertyName} must not be copied into entity-change audit payloads."
        );
    }
}

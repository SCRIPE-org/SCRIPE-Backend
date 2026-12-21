using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Application.Tests.Persistence;

public sealed class IdentityAuditRedactionMetadataTests
{
    [Fact]
    public void User_personal_and_authentication_values_are_marked_for_audit_redaction()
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
    public void Admin_personal_and_authentication_values_are_marked_for_audit_redaction()
    {
        AssertRedacted<Admin>(nameof(Admin.FirstName));
        AssertRedacted<Admin>(nameof(Admin.LastName));
        AssertRedacted<Admin>(nameof(Admin.PhoneNumber));
        AssertRedacted<Admin>(nameof(Admin.Email));
        AssertRedacted<Admin>(nameof(Admin.Username));
        AssertRedacted<Admin>(nameof(Admin.PasswordHash));
        AssertRedacted<Admin>(nameof(Admin.AccountSetupTokenHash));
        AssertRedacted<Admin>(nameof(Admin.MagicLinkTokenHash));
        AssertRedacted<Admin>(nameof(Admin.PasswordResetTokenHash));
        AssertRedacted<Admin>(nameof(Admin.TwoFactorSecret));
        AssertRedacted<Admin>(nameof(Admin.BackupCodesJson));
        AssertRedacted<Admin>(nameof(Admin.LastTwoFactorCodeUsed));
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
        AssertRedacted<AdminPasskey>(nameof(AdminPasskey.CredentialId));
        AssertRedacted<AdminPasskey>(nameof(AdminPasskey.PublicKey));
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

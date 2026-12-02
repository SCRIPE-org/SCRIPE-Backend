using AstraFlow.Assertions;
using Identity.Application.Abstractions;

namespace Identity.Application.Tests;

/// <summary>
/// Locks in which SAML <c>AuthnContextClassRef</c> values prove MFA (hybrid IdP MFA trust).
/// </summary>
public sealed class SamlAuthnContextClassifierTests
{
    [Theory]
    [InlineData("urn:oasis:names:tc:SAML:2.0:ac:classes:MobileTwoFactorContract")]
    [InlineData("urn:oasis:names:tc:SAML:2.0:ac:classes:MobileTwoFactorUnregistered")]
    [InlineData("urn:oasis:names:tc:SAML:2.0:ac:classes:TimeSyncToken")]
    [InlineData("urn:oasis:names:tc:SAML:2.0:ac:classes:SmartcardPKI")]
    [InlineData("urn:oasis:names:tc:SAML:2.0:ac:classes:Smartcard")]
    [InlineData("urn:oasis:names:tc:SAML:2.0:ac:classes:X509")]
    [InlineData("urn:oasis:names:tc:SAML:2.0:ac:classes:PGP")]
    [InlineData("urn:oasis:names:tc:SAML:2.0:ac:classes:TLSClient")]
    [InlineData("http://schemas.microsoft.com/claims/MFA")]
    [InlineData("https://refeds.org/profile/mfa")]
    [InlineData("urn:example:ac:multifactor")]
    [InlineData("urn:example:ac:OTP")]
    [InlineData("urn:example:ac:FIDO2")]
    [InlineData("urn:example:ac:hwk")]
    [InlineData("urn:example:ac:SWK")]
    public void IsMultiFactor_MfaClasses_ReturnsTrue(string classRef)
    {
        SamlAuthnContextClassifier.IsMultiFactor(classRef).Should().BeTrue();
    }

    [Theory]
    [InlineData("urn:oasis:names:tc:SAML:2.0:ac:classes:Kerberos")]
    [InlineData("urn:oasis:names:tc:SAML:2.0:ac:classes:IntegratedWindowsAuthentication")]
    [InlineData("urn:oasis:names:tc:SAML:2.0:ac:classes:PasswordProtectedTransport")]
    [InlineData("urn:oasis:names:tc:SAML:2.0:ac:classes:Password")]
    [InlineData("urn:oasis:names:tc:SAML:2.0:ac:classes:unspecified")]
    [InlineData("urn:federation:authentication:windows")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void IsMultiFactor_SingleFactorOrEmpty_ReturnsFalse(string? classRef)
    {
        SamlAuthnContextClassifier.IsMultiFactor(classRef).Should().BeFalse();
    }

    [Fact]
    public void IsMultiFactor_AnyMfaClassInCollection_ReturnsTrue()
    {
        SamlAuthnContextClassifier
            .IsMultiFactor([
                "urn:oasis:names:tc:SAML:2.0:ac:classes:Password",
                "urn:oasis:names:tc:SAML:2.0:ac:classes:TimeSyncToken",
            ])
            .Should()
            .BeTrue();

        SamlAuthnContextClassifier
            .IsMultiFactor(["urn:oasis:names:tc:SAML:2.0:ac:classes:Kerberos"])
            .Should()
            .BeFalse();

        SamlAuthnContextClassifier.IsMultiFactor((IEnumerable<string?>?)null).Should().BeFalse();
    }
}

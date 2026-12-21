using AstraFlow.Assertions;
using Identity.Application.Commands.Auth;
using Identity.Application.Commands.CustomerAccount;
using Identity.Application.Commands.QrLogin;
using Identity.Application.Commands.Signup;
using Identity.Domain.Entities;
using Xunit;

namespace Identity.Application.Tests;

public sealed class SessionDeviceInfoValidationTests
{
    [Theory]
    [InlineData(212)]
    [InlineData(500)]
    [InlineData(501)]
    [InlineData(8192)]
    public void OptionalDeviceInfo_DoesNotBlockAuthenticationCommands(int length)
    {
        var deviceInfo = new string('x', length);

        new AdminLoginCommandValidator()
            .Validate(new AdminLoginCommand("admin", "Password!123", null, deviceInfo, null))
            .IsValid.Should()
            .BeTrue();
        new CustomerAccountLoginCommandValidator()
            .Validate(new CustomerAccountLoginCommand("user", "Password!123", deviceInfo, null))
            .IsValid.Should()
            .BeTrue();
        new RefreshTokenCommandValidator()
            .Validate(new RefreshTokenCommand("valid-token", deviceInfo, null))
            .IsValid.Should()
            .BeTrue();
        new ExternalLoginCommandValidator()
            .Validate(new ExternalLoginCommand("google", "valid-token", deviceInfo, null))
            .IsValid.Should()
            .BeTrue();
        new VerifyPhoneOtpLoginCommandValidator()
            .Validate(new VerifyPhoneOtpLoginCommand("admin", "123456", null, deviceInfo, null))
            .IsValid.Should()
            .BeTrue();
        new ApproveQrSessionCommandValidator()
            .Validate(new ApproveQrSessionCommand("valid-token", deviceInfo, null))
            .IsValid.Should()
            .BeTrue();
        new CreateQrSessionCommandValidator()
            .Validate(new CreateQrSessionCommand(null, null, deviceInfo))
            .IsValid.Should()
            .BeTrue();
        new VerifyMagicLinkLoginCommandValidator()
            .Validate(new VerifyMagicLinkLoginCommand("valid-token", null, deviceInfo, null))
            .IsValid.Should()
            .BeTrue();
        new ConsumeSignupSessionCommandValidator()
            .Validate(new ConsumeSignupSessionCommand("valid-signup", deviceInfo, null))
            .IsValid.Should()
            .BeTrue();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(212)]
    [InlineData(500)]
    public void RefreshToken_PreservesDeviceInfoWithinStorageLimit(int length)
    {
        var deviceInfo = new string('x', length);
        var token = new RefreshToken { DeviceInfo = deviceInfo };

        token.DeviceInfo.Should().Be(deviceInfo);
    }

    [Theory]
    [InlineData(501)]
    [InlineData(8192)]
    public void RefreshToken_OmitsOversizedUntrustedMetadataInsteadOfTruncatingIt(int length)
    {
        var token = new RefreshToken { DeviceInfo = new string('x', length) };

        token.DeviceInfo.Should().BeNull();
    }

    [Theory]
    [InlineData(500)]
    [InlineData(501)]
    [InlineData(8192)]
    public void QrLoginSession_KeepsBoundedUserAgentForDeviceApproval(int length)
    {
        var fullUserAgent = "Mozilla/5.0 " + new string('x', length);
        var session = new QrLoginSession { InitiatorUserAgent = fullUserAgent };

        session
            .InitiatorUserAgent.Should()
            .Be(
                fullUserAgent[
                    ..Math.Min(fullUserAgent.Length, QrLoginSession.MaxInitiatorUserAgentLength)
                ]
            );
    }

    [Fact]
    public void RefreshToken_DoesNotPersistIncompleteJsonMetadata()
    {
        var oversizedJson = System.Text.Json.JsonSerializer.Serialize(
            new { userAgent = new string('X', 500) }
        );
        var token = new RefreshToken { DeviceInfo = oversizedJson };

        token.DeviceInfo.Should().BeNull();
        var normalJson = System.Text.Json.JsonSerializer.Serialize(new { userAgent = "Chrome" });
        token.DeviceInfo = normalJson;
        token.DeviceInfo.Should().Be(normalJson);
    }
}

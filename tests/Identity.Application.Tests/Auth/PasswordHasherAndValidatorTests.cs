using AstraFlow.Assertions;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Infrastructure.Services;
using NSubstitute;

namespace Identity.Application.Tests.Auth;

/// <summary>
/// Unit tests covering <see cref="PasswordHasher"/> (<c>$s2$</c> SHA-256 pre-hash + BCrypt wf 12,
/// &gt;72-byte UTF-8 distinction, embedded NUL-byte separation, legacy <c>$2a$</c>/<c>$2b$</c>/<c>$2y$</c> compatibility),
/// <see cref="BreachedPasswordChecker"/> embedded denylist, and <see cref="TenantPasswordValidator"/> rules.
/// </summary>
public sealed class PasswordHasherAndValidatorTests
{
    private static ILocalizer CreateLocalizer()
    {
        var l = Substitute.For<ILocalizer>();
        l[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        l[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.Arg<string>());
        return l;
    }

    [Fact]
    public void PasswordHasher_ShouldUseVersionedPreHashAndDistinguishBeyond72BytesAndNulBytes()
    {
        var hasher = new PasswordHasher();

        var shortHash = hasher.Hash("Strong!Pass#2026");
        shortHash.StartsWith("$s2$", StringComparison.Ordinal).Should().BeTrue();
        shortHash.Contains("$12$", StringComparison.Ordinal).Should().BeTrue();
        hasher.Verify("Strong!Pass#2026", shortHash).Should().BeTrue();
        hasher.Verify("Wrong!Pass#2026", shortHash).Should().BeFalse();

        // Standard BCrypt silently truncates after 72 bytes; $s2$ SHA-256 pre-hash preserves full tail entropy
        var prefix72 = new string('x', 72);
        var longA = prefix72 + "AlphaTail!1";
        var longB = prefix72 + "BravoTail!2";
        var longHashA = hasher.Hash(longA);
        hasher.Verify(longA, longHashA).Should().BeTrue();
        hasher.Verify(longB, longHashA).Should().BeFalse();

        // Standard BCrypt C-string bindings truncate on NUL; $s2$ pre-hashes full UTF-8 byte sequence
        var nulHash = hasher.Hash("Prefix\0First");
        hasher.Verify("Prefix\0First", nulHash).Should().BeTrue();
        hasher.Verify("Prefix\0Second", nulHash).Should().BeFalse();
        hasher.Verify("Prefix", nulHash).Should().BeFalse();
    }

    [Fact]
    public void PasswordHasher_ShouldVerifyLegacy2a2b2yHashesAndRejectInvalidInputs()
    {
        var hasher = new PasswordHasher();
        var legacy2a = BCrypt.Net.BCrypt.HashPassword("LegacyPass#99", 4);
        var legacy2b = string.Concat("$2b$", legacy2a[4..]);
        var legacy2y = string.Concat("$2y$", legacy2a[4..]);

        hasher.Verify("LegacyPass#99", legacy2a).Should().BeTrue();
        hasher.Verify("LegacyPass#99", legacy2b).Should().BeTrue();
        hasher.Verify("LegacyPass#99", legacy2y).Should().BeTrue();
        hasher.Verify("WrongLegacy#99", legacy2a).Should().BeFalse();

        hasher.Verify(string.Empty, legacy2a).Should().BeFalse();
        hasher.Verify("LegacyPass#99", string.Empty).Should().BeFalse();
        hasher.Verify("LegacyPass#99", "not-a-valid-bcrypt-hash").Should().BeFalse();
    }

    [Fact]
    public void BreachedPasswordChecker_ShouldEnforceEmbeddedDenylistNfkcAndContextTokens()
    {
        BreachedPasswordChecker.DenylistCount.Should().BeGreaterThan(8000);

        BreachedPasswordChecker.IsBreached("!123password").Should().BeTrue();
        // Fullwidth NFKC variant of "!123password"
        BreachedPasswordChecker
            .IsBreached("\uFF01\uFF11\uFF12\uFF13\uFF30\uFF21\uFF33\uFF33\uFF37\uFF2F\uFF32\uFF24")
            .Should()
            .BeTrue();
        BreachedPasswordChecker.IsBreached("zzzzzzzz").Should().BeTrue();
        BreachedPasswordChecker.IsBreached("Correct Horse 9# Battery").Should().BeFalse();

        var ctx = new PasswordValidationContext(
            Email: "omar.hassan@club.test",
            Username: "coach_omar",
            FirstName: "Omar",
            LastName: "Hassan",
            TenantName: "Cairo Tigers",
            TenantCode: "alahly"
        );

        BreachedPasswordChecker.ContainsContextIdentifier("MyScripe99!", ctx).Should().BeTrue();
        BreachedPasswordChecker.ContainsContextIdentifier("AlAhly!2026#", ctx).Should().BeTrue();
        BreachedPasswordChecker.ContainsContextIdentifier("Omar!Safe#99", ctx).Should().BeTrue();
        BreachedPasswordChecker
            .ContainsContextIdentifier("Unique!Vault#99", ctx)
            .Should()
            .BeFalse();
    }

    [Fact]
    public async Task TenantPasswordValidator_ShouldEnforceComplexityMaxLengthSpacesAndBreachedToggle()
    {
        var tenantId = Guid.NewGuid();
        var policyService = Substitute.For<ISecurityPolicyService>();
        var sut = new TenantPasswordValidator(policyService, CreateLocalizer());

        policyService
            .GetPasswordPolicyAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new PasswordPolicyDto(
                    MinLength: 10,
                    MaxLength: 128,
                    RequireUppercase: true,
                    RequireLowercase: true,
                    RequireDigit: true,
                    RequireSpecial: true,
                    ExpiryDays: 90,
                    HistoryCount: 5,
                    CheckBreachedPasswords: true
                )
            );

        // Interior spaces are allowed in passphrases when complexity requirements are satisfied
        var passphraseRes = await sut.ValidateAsync(
            "Correct Horse 9# Battery",
            tenantId,
            new PasswordValidationContext(TenantId: tenantId, Email: "user@club.test"),
            CancellationToken.None
        );
        passphraseRes.IsSuccess.Should().BeTrue();

        // 129 characters violates MaxLength 128
        var tooLong = "Ab1!" + new string('k', 125);
        var tooLongRes = await sut.ValidateAsync(tooLong, tenantId, CancellationToken.None);
        tooLongRes.IsFailure.Should().BeTrue();
        tooLongRes.Error.Code.Should().Be(ErrorCodes.PasswordMaxLength);

        // Missing lowercase / special triggers complexity codes
        var noLower = await sut.ValidateAsync("ALLUPPER99!", tenantId, CancellationToken.None);
        noLower.IsFailure.Should().BeTrue();
        noLower.Error.Code.Should().Be(ErrorCodes.PasswordLowercase);

        // Personal identifier inside candidate fails context check
        var personal = await sut.ValidateAsync(
            "Hassan!Vault99",
            tenantId,
            new PasswordValidationContext(TenantId: tenantId, LastName: "Hassan"),
            CancellationToken.None
        );
        personal.IsFailure.Should().BeTrue();
        personal.Error.Code.Should().Be(ErrorCodes.PasswordContainsPersonalInfo);

        // Breached denylist check obeys CheckBreachedPasswords flag
        var breachedTenantId = Guid.NewGuid();
        policyService
            .GetPasswordPolicyAsync(breachedTenantId, Arg.Any<CancellationToken>())
            .Returns(
                new PasswordPolicyDto(
                    8,
                    128,
                    false,
                    true,
                    true,
                    true,
                    null,
                    5,
                    CheckBreachedPasswords: true
                ),
                new PasswordPolicyDto(
                    8,
                    128,
                    false,
                    true,
                    true,
                    true,
                    null,
                    5,
                    CheckBreachedPasswords: false
                )
            );

        var blockedBreach = await sut.ValidateAsync(
            "!123password",
            breachedTenantId,
            CancellationToken.None
        );
        blockedBreach.IsFailure.Should().BeTrue();
        blockedBreach.Error.Code.Should().Be(ErrorCodes.PasswordBreached);

        var allowedWhenDisabled = await sut.ValidateAsync(
            "!123password",
            breachedTenantId,
            CancellationToken.None
        );
        allowedWhenDisabled.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task TenantPasswordValidator_ShouldEvaluatePasswordExpiryAndPolicyDtoMapping()
    {
        var tenantId = Guid.NewGuid();
        var policyService = Substitute.For<ISecurityPolicyService>();
        policyService
            .GetPasswordPolicyAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new PasswordPolicyDto(
                    12,
                    128,
                    true,
                    true,
                    true,
                    false,
                    ExpiryDays: 90,
                    HistoryCount: 7,
                    CheckBreachedPasswords: true
                )
            );

        var sut = new TenantPasswordValidator(policyService, CreateLocalizer());

        (await sut.IsPasswordExpiredAsync(null, tenantId)).Should().BeFalse();
        (await sut.IsPasswordExpiredAsync(DateTime.UtcNow.AddDays(-91), tenantId))
            .Should()
            .BeTrue();
        (await sut.IsPasswordExpiredAsync(DateTime.UtcNow.AddDays(-89), tenantId))
            .Should()
            .BeFalse();

        var mapped = await sut.GetPasswordPolicyAsync(tenantId);
        mapped.MinLength.Should().Be(12);
        mapped.MaxLength.Should().Be(128);
        mapped.RequireUppercase.Should().BeTrue();
        mapped.RequireLowercase.Should().BeTrue();
        mapped.RequireNumber.Should().BeTrue();
        mapped.RequireSpecial.Should().BeFalse();
        mapped.HistoryCount.Should().Be(7);
        mapped.ExpiryDays.Should().Be(90);
        mapped.CheckBreachedPasswords.Should().BeTrue();
    }
}

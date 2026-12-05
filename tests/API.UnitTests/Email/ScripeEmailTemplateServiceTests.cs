using AstraFlow.Assertions;
using Communication.Infrastructure.Services;
using Xunit;

namespace API.UnitTests.Email;

public sealed class ScripeEmailTemplateServiceTests
{
    private readonly ScripeEmailTemplateService _service = new();

    [Fact]
    public void Render_SignupVerification_ReturnsExpectedSubjectAndCode()
    {
        // Arrange
        var data = new Dictionary<string, string> { ["UserName"] = "Alex", ["Code"] = "987654" };

        // Act
        var (subject, htmlBody, plainTextBody) = _service.Render("SignupVerification", data);

        // Assert
        subject.Should().Be("Verify your email address — SCRIPE");
        htmlBody.Should().Contain("987654");
        htmlBody.Should().Contain("Alex");
        plainTextBody.Should().Contain("987654");
        plainTextBody.Should().NotContain("<table");
        plainTextBody.Should().NotContain("</div>");
    }

    [Fact]
    public void Render_PasswordReset_ReturnsExpectedSubjectAndCode()
    {
        // Arrange
        var data = new Dictionary<string, string> { ["UserName"] = "Taylor", ["Code"] = "123456" };

        // Act
        var (subject, htmlBody, plainTextBody) = _service.Render("PasswordReset", data);

        // Assert
        subject.Should().Be("Reset your password — SCRIPE");
        htmlBody.Should().Contain("123456");
        plainTextBody.Should().Contain("123456");
    }

    [Fact]
    public void Render_UnknownTemplate_FallsBackToDefaultNotification()
    {
        // Arrange
        var data = new Dictionary<string, string> { ["Code"] = "REF-999" };

        // Act
        var (subject, htmlBody, plainTextBody) = _service.Render("NonExistentTemplate", data);

        // Assert
        subject.Should().Be("Notification — SCRIPE");
        htmlBody.Should().Contain("REF-999");
        plainTextBody.Should().Contain("REF-999");
    }

    [Fact]
    public void BuildPlainTextAlternative_StripsHtmlTagsAndDecodesEntities()
    {
        // Arrange
        var html =
            "<p>Hello &amp; welcome to <strong>SCRIPE</strong>!</p><br/><div>Code: 123456</div>";

        // Act
        var plain = _service.BuildPlainTextAlternative(html);

        // Assert
        plain.Should().Be("Hello & welcome to SCRIPE!\n\nCode: 123456");
    }

    [Fact]
    public void Render_SignupContactSales_SanitizesCrLfInRenderedSubject()
    {
        var data = new Dictionary<string, string>
        {
            ["AdminName"] = "Tariq",
            ["TenantName"] = "Nile\r\nClub",
            ["EditionName"] = "Enterprise\r\nBcc: evil@attacker.example",
            ["Email"] = "tariq@nile.example",
        };

        var (subject, _, _) = _service.Render("SignupContactSales", data);

        subject.Should().NotContain("\r");
        subject.Should().NotContain("\n");
        subject
            .Should()
            .Be("We received your Enterprise Bcc: evil@attacker.example request — SCRIPE");
    }

    [Fact]
    public void Render_PasswordResetAndMagicLink_HonorDynamicExpiryFragmentAndArabicRtl()
    {
        var otpData = new Dictionary<string, string>
        {
            ["UserName"] = "Taylor",
            ["Code"] = "654321",
            ["ExpiresInMinutes"] = "25",
        };
        var (_, otpHtml, otpText) = _service.Render("PasswordReset", otpData);
        otpHtml.Should().Contain("25 minutes");
        otpText.Should().Contain("25 minutes");

        var magicData = new Dictionary<string, string>
        {
            ["UserName"] = "Nadia",
            ["ResetUrl"] =
                "https://portal.scripe.org/reset-password#token=tok-123&email=nadia%40club.test",
            ["ExpiresInMinutes"] = "15",
            ["Language"] = "ar",
        };
        var (arSubject, arHtml, arText) = _service.Render("PasswordResetMagicLink", magicData);
        arSubject.Should().Contain("SCRIPE");
        arHtml.Should().Contain("#token=tok-123&amp;email=nadia%40club.test");
        arHtml.Should().Contain("15 دقيقة");
        arHtml.Should().Contain("dir=\"rtl\"");
        arText.Should().Contain("#token=tok-123&email=nadia%40club.test");
        arText.Should().Contain("15 دقيقة");

        var magicLoginData = new Dictionary<string, string>
        {
            ["UserName"] = "Sam",
            ["MagicLinkUrl"] =
                "https://portal.scripe.org/magic#token=login-1&email=sam%40club.test",
            ["ExpiresInMinutes"] = "18<script>",
        };
        var (_, loginHtml, loginText) = _service.Render("MagicLinkLogin", magicLoginData);
        loginHtml.Should().Contain("18&lt;script&gt; minutes");
        loginHtml.Should().Contain("#token=login-1&amp;email=sam%40club.test");
        loginHtml.Should().NotContain("<script>");
        loginText.Should().Contain("#token=login-1&email=sam%40club.test");
    }

    [Fact]
    public void Render_EscapesHtmlInFields_RejectsJavascriptUrls_AndWiresFinalizeTrialAndQrPlaceholders()
    {
        var setupData = new Dictionary<string, string>
        {
            ["TenantName"] = "Ahly <script>alert(1)</script>",
            ["Username"] = "admin<b>x</b>",
            ["SetupUrl"] = "javascript:alert(1)",
            ["ExpiryHours"] = "24<img src=x onerror=alert(1)>",
        };
        var (_, setupHtml, _) = _service.Render("AccountSetup", setupData);
        setupHtml.Should().NotContain("<script>");
        setupHtml.Should().NotContain("javascript:alert(1)");
        setupHtml.Should().Contain("Ahly &lt;script&gt;alert(1)&lt;/script&gt;");

        var checkoutData = new Dictionary<string, string>
        {
            ["AdminName"] = "Seif",
            ["TenantName"] = "Al-Ahly SC",
            ["EditionName"] = "",
            ["Subdomain"] = "ahly",
            ["LoginUrl"] = "https://ahly.scripe.org/login",
            ["FinalizeUrl"] = "https://app.scripe.org/signup/finalize?ref=sess_123",
            ["TrialEndsOn"] = "December 31, 2026",
        };
        var (_, checkoutHtml, checkoutText) = _service.Render(
            "SignupCheckoutCompleted",
            checkoutData
        );
        checkoutHtml.Should().Contain("https://app.scripe.org/signup/finalize?ref=sess_123");
        checkoutHtml.Should().Contain("December 31, 2026");
        checkoutHtml.Should().Contain("Subscription");
        checkoutText.Should().Contain("https://app.scripe.org/signup/finalize?ref=sess_123");

        var paymentData = new Dictionary<string, string>
        {
            ["TenantName"] = "Al-Ahly SC",
            ["EditionName"] = "Sports Enterprise",
            ["PaymentUrl"] = "https://pay.scripe.org/checkout/1",
            ["QrCodeDataUri"] = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAUA",
        };
        var (_, paymentHtml, paymentText) = _service.Render("PaymentLink", paymentData);
        paymentHtml.Should().Contain("data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAUA");
        paymentText.Should().Contain("Plan: Sports Enterprise");
    }
}

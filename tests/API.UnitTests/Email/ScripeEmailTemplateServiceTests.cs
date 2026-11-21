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
}

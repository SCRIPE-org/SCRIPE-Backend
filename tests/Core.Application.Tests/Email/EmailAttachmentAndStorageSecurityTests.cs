using System.Security;
using AstraFlow.Assertions;
using Core.Application.Emails;
using Core.Infrastructure.Settings;
using Core.Infrastructure.Storage;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace Core.Application.Tests.Email;

/// <summary>
/// Regression tests verifying email attachment path allowlisting, LocalBlobStorage
/// container traversal prevention, and shared email URL/header security policies.
/// </summary>
public sealed class EmailAttachmentAndStorageSecurityTests
{
    [Theory]
    [InlineData("https://x.invalid/%2e%2e/appsettings.json")]
    [InlineData("https://x.invalid/../appsettings.json")]
    [InlineData("/api/files/email-attachments/../appsettings.json")]
    [InlineData("/api/files/documents/confidential.pdf")]
    [InlineData("/api/files/pdfs/statement.pdf")]
    [InlineData("/api/files/email-attachments/sub/nested.pdf")]
    [InlineData("/api/files/email-attachments/payload.exe")]
    [InlineData("file:///etc/passwd")]
    public void TryNormalizeAttachmentUrl_RejectsTraversalCrossSchemeAndDisallowedExtensions(
        string maliciousUrl
    )
    {
        var accepted = EmailAttachmentPathPolicy.TryNormalizeAttachmentUrl(
            maliciousUrl,
            out _,
            out _
        );

        accepted.Should().BeFalse();
    }

    [Theory]
    [InlineData("/api/files/email-attachments/abcd1234_invoice.pdf", "abcd1234_invoice.pdf")]
    [InlineData("api/files/email-attachments/report_2026.xlsx", "report_2026.xlsx")]
    [InlineData(
        "https://cdn.scripe.org/email-attachments/abcd1234_photo.png",
        "abcd1234_photo.png"
    )]
    public void TryNormalizeAttachmentUrl_AcceptsValidEmailAttachmentPaths(
        string validUrl,
        string expectedFileName
    )
    {
        var accepted = EmailAttachmentPathPolicy.TryNormalizeAttachmentUrl(
            validUrl,
            out var normalized,
            out var fileName
        );

        accepted.Should().BeTrue();
        fileName.Should().Be(expectedFileName);
        normalized.Should().EndWith(expectedFileName);
    }

    [Theory]
    [InlineData("..")]
    [InlineData("../Host")]
    [InlineData("email-attachments/..")]
    [InlineData("container\\..\\escape")]
    [InlineData("/rooted")]
    public async Task LocalBlobStorage_DownloadAsync_ThrowsSecurityExceptionOnUnsafeContainer(
        string unsafeContainer
    )
    {
        var env = Substitute.For<IHostEnvironment>();
        env.ContentRootPath.Returns(Path.GetTempPath());
        var storage = new LocalBlobStorage(
            Microsoft.Extensions.Options.Options.Create(
                new BlobStorageSettings { BasePath = "FileHost" }
            ),
            env,
            NullLogger<LocalBlobStorage>.Instance
        );

        await Assert.ThrowsAsync<SecurityException>(() =>
            storage.DownloadAsync(unsafeContainer, "appsettings.json")
        );
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:text/html,<script>alert(1)</script>")]
    [InlineData("vbscript:msgbox(1)")]
    [InlineData("//evil.example/phish")]
    public void SafeHttpUrl_RejectsNonHttpSchemes(string unsafeUrl)
    {
        EmailSecurityPolicies.SafeHttpUrl(unsafeUrl).Should().Be("#");
    }

    [Fact]
    public void IsSafePngDataUri_AllowsBase64Png_AndRejectsSvgOrScriptDataUris()
    {
        EmailSecurityPolicies
            .IsSafePngDataUri("data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAUA")
            .Should()
            .BeTrue();

        EmailSecurityPolicies
            .IsSafePngDataUri("data:image/svg+xml;base64,PHN2ZyBvbmxvYWQ9YWxlcnQoMSk+")
            .Should()
            .BeFalse();
    }

    [Fact]
    public void SanitizeDisplayName_StripsRfc5322AddressDelimiters()
    {
        var sanitized = EmailSecurityPolicies.SanitizeDisplayName(
            "SCRIPE <spoof@evil.example>, \"Admin\""
        );

        sanitized.Should().NotContain("<");
        sanitized.Should().NotContain(">");
        sanitized.Should().NotContain("\"");
        sanitized.Should().NotContain(",");
    }
}

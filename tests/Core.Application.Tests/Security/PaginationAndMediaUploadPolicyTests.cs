using System.Text;
using AstraFlow.Assertions;
using Core.Application.Common;
using Core.Application.Features.Webhooks;
using Core.Application.Security;

namespace Core.Application.Tests.Security;

public sealed class PaginationAndMediaUploadPolicyTests
{
    [Fact]
    public void PaginationBounds_ClampsPagesAndPageSizes()
    {
        PaginationBounds.NormalizePage(-10).Should().Be(1);
        PaginationBounds.NormalizePage(0).Should().Be(1);
        PaginationBounds.NormalizePage(4).Should().Be(4);

        PaginationBounds.NormalizePageSize(-5).Should().Be(1);
        PaginationBounds.NormalizePageSize(0).Should().Be(1);
        PaginationBounds.NormalizePageSize(50).Should().Be(50);
        PaginationBounds.NormalizePageSize(5000).Should().Be(100);

        var page = 0;
        var pageSize = 250;
        PaginationBounds.Normalize(ref page, ref pageSize);
        page.Should().Be(1);
        pageSize.Should().Be(100);
    }

    [Fact]
    public void MediaUploadSecurityPolicy_StripsInlineStyleSvg_AndValidatesVideoSignatures()
    {
        const string svg = """
            <svg xmlns="http://www.w3.org/2000/svg">
              <rect width="20" height="20" style="background:url(https://evil.example/leak)" />
              <set attributeName="style" to="filter:url(#x)" />
            </svg>
            """;

        var sanitized = MediaUploadSecurityPolicy.SanitizeSvgContent(svg);
        sanitized.Should().NotContain("style=");
        sanitized.Should().NotContain("<set");
        sanitized.Should().Contain("<rect width=\"20\" height=\"20\"");

        var validMp4 = new byte[] { 0, 0, 0, 0x18, 0x66, 0x74, 0x79, 0x70, 0x69, 0x73, 0x6F, 0x6D };
        var validMov = new byte[] { 0, 0, 0, 0x20, 0x6D, 0x6F, 0x6F, 0x76, 0, 0, 0, 0 };
        var validAvi = new byte[]
        {
            0x52, 0x49, 0x46, 0x46, 0x10, 0, 0, 0, 0x41, 0x56, 0x49, 0x20,
        };
        var spoofed = Encoding.ASCII.GetBytes("MZ\x90\x00NotAVideoContainer");

        using var mp4Stream = new MemoryStream(validMp4);
        using var movStream = new MemoryStream(validMov);
        using var aviStream = new MemoryStream(validAvi);
        using var spoofStream = new MemoryStream(spoofed);

        MediaUploadSecurityPolicy.ValidateMagicBytes(mp4Stream, "mp4").Should().BeTrue();
        mp4Stream.Position.Should().Be(0);
        MediaUploadSecurityPolicy.ValidateMagicBytes(movStream, ".mov").Should().BeTrue();
        MediaUploadSecurityPolicy.ValidateMagicBytes(aviStream, "avi").Should().BeTrue();
        MediaUploadSecurityPolicy.ValidateMagicBytes(spoofStream, "mp4").Should().BeFalse();
        MediaUploadSecurityPolicy.ValidateMagicBytes(spoofStream, "mov").Should().BeFalse();
        MediaUploadSecurityPolicy.ValidateMagicBytes(spoofStream, "avi").Should().BeFalse();
    }

    [Theory]
    [InlineData("https://localhost./webhook", false)]
    [InlineData("https://sub.localhost/webhook", false)]
    [InlineData("https://metadata.google.internal./", false)]
    [InlineData("https://webhooks.partner.example/events", true)]
    public void WebhookUrlPolicy_BlocksTrailingDotAndLocalhostSubdomains(string url, bool expected)
    {
        WebhookUrlPolicy.IsStructurallyValid(url).Should().Be(expected);
    }
}

using AstraFlow.Assertions;
using Core.Application.Emails;

namespace Core.Application.Tests.Email;

/// <summary>
/// Unit tests verifying CR/LF and control-character sanitization in <see cref="EmailHeaderSanitizer"/>.
/// </summary>
public sealed class EmailHeaderSanitizerTests
{
    /// <summary>
    /// Verifies that header values strip CR, LF, NUL, and Unicode line separators without corrupting valid text.
    /// </summary>
    [Theory]
    [InlineData("Acme\r\nBcc: attacker@evil.example", "Acme Bcc: attacker@evil.example")]
    [InlineData("Line1\nLine2\rLine3", "Line1 Line2 Line3")]
    [InlineData("TrailingBreak\r\n", "TrailingBreak")]
    [InlineData("Null\0Byte\tTab", "Null Byte Tab")]
    [InlineData("Unicode\u2028Sep\u2029Next\u0085Line", "Unicode Sep Next Line")]
    [InlineData("  Cairo Sporting Club  ", "Cairo Sporting Club")]
    [InlineData("نادي الأهلي — طلب تواصل", "نادي الأهلي — طلب تواصل")]
    public void Sanitize_RemovesLineBreaksAndControlCharsCleanly(string input, string expected)
    {
        EmailHeaderSanitizer.Sanitize(input).Should().Be(expected);
    }

    /// <summary>
    /// Verifies that null, empty, and whitespace-only header inputs normalize to empty string.
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\r\n\t")]
    public void Sanitize_BlankInputs_ReturnEmptyString(string? input)
    {
        EmailHeaderSanitizer.Sanitize(input).Should().BeEmpty();
    }

    /// <summary>
    /// Verifies that email address sanitization removes embedded line breaks and control characters.
    /// </summary>
    [Theory]
    [InlineData("  sales@scripe.org\r\n ", "sales@scripe.org")]
    [InlineData("user@example.com\r\nBcc:evil@x.com", "user@example.comBcc:evil@x.com")]
    [InlineData(null, "")]
    public void SanitizeAddress_RemovesWhitespaceAndControlCharacters(
        string? input,
        string expected
    )
    {
        EmailHeaderSanitizer.SanitizeAddress(input).Should().Be(expected);
    }
}

using AstraFlow.Assertions;
using Core.Application.Features.Html;
using Xunit;

namespace Core.Application.Tests;

/// <summary>
/// The corpus is weighted towards constructs the regex denylist this replaces let through, because
/// those are the cases that prove the change was worth making rather than merely different.
/// </summary>
public class HtmlAllowlistSanitizerTests
{
    // ── Cases the old denylist demonstrably missed ────────────────────────────────────────────

    [Fact]
    public void An_unclosed_script_is_removed()
    {
        // The old pattern was <script[^>]*>.*?</script>, which requires the closing tag. A browser
        // does not. This single case is most of the reason a regex denylist cannot hold.
        var result = HtmlAllowlistSanitizer.SanitizeEmail("<p>Hi</p><script>alert(1)");

        result.Should().NotContain("script");
        result.Should().NotContain("alert");
    }

    [Fact]
    public void The_body_of_a_removed_element_goes_with_it()
    {
        // KeepChildNodes = false. Keeping the children would paste the script source into the
        // visible email body as text.
        var result = HtmlAllowlistSanitizer.SanitizeEmail("<script>var x = 'secret';</script>");

        result.Should().NotContain("secret");
    }

    [Fact]
    public void A_style_block_is_removed_even_though_the_denylist_preserved_it_deliberately()
    {
        var result = HtmlAllowlistSanitizer.SanitizeEmail(
            "<style>@import url('http://evil.test/x.css');</style><p>Hi</p>"
        );

        result.Should().NotContain("style");
        result.Should().NotContain("evil.test");
        result.Should().Contain("Hi");
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("jAvAsCrIpT:alert(1)")]
    [InlineData("java&#115;cript:alert(1)")]
    [InlineData("  javascript:alert(1)")]
    [InlineData("java\tscript:alert(1)")]
    [InlineData("data:text/html;base64,PHNjcmlwdD5hbGVydCgxKTwvc2NyaXB0Pg==")]
    [InlineData("vbscript:msgbox(1)")]
    [InlineData("file:///etc/passwd")]
    public void A_dangerous_href_scheme_does_not_survive(string href)
    {
        // The old rule matched a literal `javascript:` inside quotes, so every spelling here except
        // the first walked straight past it.
        //
        // Asserted as "no href attribute survives at all" rather than "the output does not contain
        // the string javascript", because the latter passes vacuously on the entity-encoded case:
        // if the sanitizer kept `java&#115;cript:` verbatim, a substring check for "javascript"
        // would be satisfied while the attack reached the mail client intact.
        var result = HtmlAllowlistSanitizer.SanitizeEmail($"""<a href="{href}">click</a>""");

        result.Should().NotContain("href");
        result.Should().NotContain("alert");
        result.Should().NotContain("msgbox");
        result.Should().NotContain("passwd");
        // The link text is harmless and is kept -- only the attribute is refused.
        result.Should().Contain("click");
    }

    [Theory]
    [InlineData("<svg onload=alert(1)></svg>")]
    [InlineData("<math><maction actiontype=\"statusline#javascript:alert(1)\">x</maction></math>")]
    [InlineData("<base href=\"http://evil.test/\">")]
    [InlineData("<meta http-equiv=\"refresh\" content=\"0;url=http://evil.test\">")]
    [InlineData("<iframe src=\"http://evil.test\"></iframe>")]
    [InlineData("<object data=\"http://evil.test\"></object>")]
    [InlineData("<embed src=\"http://evil.test\">")]
    [InlineData("<form action=\"http://evil.test\"><input name=\"x\"></form>")]
    [InlineData("<link rel=\"stylesheet\" href=\"http://evil.test/x.css\">")]
    public void An_element_outside_the_allowlist_does_not_survive(string html)
    {
        var result = HtmlAllowlistSanitizer.SanitizeEmail(html);

        result.Should().NotContain("evil.test");
        result.Should().NotContain("alert(1)");
        result.Should().NotContain("<iframe");
        result.Should().NotContain("<form");
        result.Should().NotContain("<svg");
    }

    [Fact]
    public void An_inline_event_handler_is_removed_from_an_otherwise_allowed_element()
    {
        var result = HtmlAllowlistSanitizer.SanitizeEmail(
            """<img src="https://cdn.test/a.png" onerror="alert(1)" alt="a">"""
        );

        result.Should().NotContain("onerror");
        result.Should().NotContain("alert");
        // The element itself is legitimate and survives.
        result.Should().Contain("https://cdn.test/a.png");
    }

    [Fact]
    public void A_css_url_pointing_at_a_script_scheme_is_removed()
    {
        var result = HtmlAllowlistSanitizer.SanitizeEmail(
            """<div style="background:url(javascript:alert(1))">x</div>"""
        );

        result.Should().NotContain("javascript");
    }

    [Fact]
    public void A_css_property_outside_the_allowlist_is_removed()
    {
        // position/z-index let content lift itself out of its container and cover the surrounding
        // UI. Neither is on the email allowlist.
        var result = HtmlAllowlistSanitizer.SanitizeEmail(
            """<div style="position:fixed;z-index:9999;color:red">x</div>"""
        );

        result.Should().NotContain("position");
        result.Should().NotContain("z-index");
        result.Should().Contain("color");
    }

    // ── What email legitimately needs must still work ─────────────────────────────────────────

    [Fact]
    public void Table_layout_and_inline_styles_survive_because_email_depends_on_them()
    {
        const string html = """
            <table border="0" cellpadding="8" cellspacing="0" style="width:100%;border-collapse:collapse">
              <tr><td align="center" bgcolor="#ffffff" style="font-family:Arial;font-size:14px">
                <a href="https://scripe.test/confirm" style="color:#0b6">Confirm</a>
              </td></tr>
            </table>
            """;

        var result = HtmlAllowlistSanitizer.SanitizeEmail(html);

        result.Should().Contain("<table");
        result.Should().Contain("cellpadding");
        result.Should().Contain("border-collapse");
        result.Should().Contain("https://scripe.test/confirm");
        result.Should().Contain("bgcolor");
    }

    [Theory]
    [InlineData("mailto:someone@scripe.test")]
    [InlineData("tel:+201234567890")]
    [InlineData("https://scripe.test/x")]
    [InlineData("http://scripe.test/x")]
    public void A_permitted_scheme_survives(string href)
    {
        var result = HtmlAllowlistSanitizer.SanitizeEmail($"""<a href="{href}">go</a>""");

        result.Should().Contain(href);
    }

    [Fact]
    public void Plain_formatted_prose_is_untouched()
    {
        const string html = "<p>Hello <strong>Ahmed</strong>, welcome.</p>";

        HtmlAllowlistSanitizer.SanitizeEmail(html).Should().Be(html);
    }

    // ── Shape and edge cases ─────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(null, "")]
    [InlineData("", "")]
    [InlineData("   ", "   ")]
    public void Empty_input_is_returned_without_parsing(string? input, string expected)
    {
        HtmlAllowlistSanitizer.SanitizeEmail(input).Should().Be(expected);
    }

    [Fact]
    public void Sanitizing_is_idempotent()
    {
        // If a second pass changed the output, the first pass would not have produced something safe
        // to store -- and EmailSanitizationWouldChange would report a false positive forever.
        const string html =
            """<p onclick="x()">Hi<script>a()</script><a href="javascript:b()">l</a></p>""";

        var once = HtmlAllowlistSanitizer.SanitizeEmail(html);

        HtmlAllowlistSanitizer.SanitizeEmail(once).Should().Be(once);
    }

    [Fact]
    public void WouldChange_is_false_for_markup_the_allowlist_accepts_verbatim()
    {
        HtmlAllowlistSanitizer
            .EmailSanitizationWouldChange("<p>Hello <b>Ahmed</b></p>")
            .Should()
            .BeFalse();
    }

    [Fact]
    public void WouldChange_is_true_when_something_was_refused()
    {
        HtmlAllowlistSanitizer
            .EmailSanitizationWouldChange("<p>Hi<script>a()</script></p>")
            .Should()
            .BeTrue();
    }

    // ── The rich-text profile is strictly tighter than the email one ──────────────────────────

    [Fact]
    public void Rich_text_permits_no_inline_style()
    {
        var result = HtmlAllowlistSanitizer.SanitizeRichText("""<p style="color:red">x</p>""");

        result.Should().NotContain("style");
        result.Should().Contain("x");
    }

    [Fact]
    public void Rich_text_lets_no_css_declaration_through_whatever_the_attribute_allowlist_says()
    {
        // Belt and braces, and the reason a mutation that re-permits the style ATTRIBUTE on the
        // rich-text profile is inert rather than dangerous: AllowedCssProperties is empty there, so
        // every declaration is refused even if the attribute itself were allowed. Asserted on the
        // declarations rather than on the attribute name, so the guarantee survives either
        // configuration.
        var result = HtmlAllowlistSanitizer.SanitizeRichText(
            """<p style="position:fixed;z-index:9;color:red;background:url(javascript:a())">x</p>"""
        );

        result.Should().NotContain("position");
        result.Should().NotContain("z-index");
        result.Should().NotContain("color");
        result.Should().NotContain("javascript");
        result.Should().Contain("x");
    }

    [Fact]
    public void Rich_text_permits_no_images_because_a_remote_url_is_a_beacon()
    {
        var result = HtmlAllowlistSanitizer.SanitizeRichText(
            """<p>a</p><img src="https://tracker.test/pixel.gif">"""
        );

        result.Should().NotContain("img");
        result.Should().NotContain("tracker.test");
    }

    [Fact]
    public void Rich_text_keeps_prose_and_links()
    {
        var result = HtmlAllowlistSanitizer.SanitizeRichText(
            """<h2>Notes</h2><p>See <a href="https://scripe.test">here</a>.</p>"""
        );

        result.Should().Contain("<h2>");
        result.Should().Contain("https://scripe.test");
    }

    [Fact]
    public void Rich_text_refuses_everything_the_email_profile_refuses()
    {
        // The tighter profile must not accidentally re-permit something by being configured
        // separately -- a real risk with two hand-written allowlists.
        const string html =
            "<script>a()</script><iframe src=\"http://evil.test\"></iframe>"
            + "<a href=\"javascript:b()\">l</a><svg onload=\"c()\"></svg>";

        var result = HtmlAllowlistSanitizer.SanitizeRichText(html);

        result.Should().NotContain("script");
        result.Should().NotContain("iframe");
        result.Should().NotContain("evil.test");
        result.Should().NotContain("javascript");
        result.Should().NotContain("svg");
    }
}

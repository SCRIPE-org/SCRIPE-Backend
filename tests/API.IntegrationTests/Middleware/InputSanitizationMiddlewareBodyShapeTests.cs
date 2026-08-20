using System.Text;
using System.Text.Json;
using API.Middleware;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace API.IntegrationTests.Middleware;

/// <summary>
/// Drives <see cref="InputSanitizationMiddleware"/> directly over a <see cref="DefaultHttpContext"/>
/// — no TestServer, no container, no fixture — to characterise exactly what it does to a JSON body
/// before model binding sees it.
///
/// Written while carving out a path for HTML-bearing fields (P-3): before narrowing a global XSS
/// guard it is worth knowing precisely what that guard currently does, including to bodies nobody
/// meant it to rewrite. Two defects surfaced that way -- email bodies losing their markup entirely,
/// and any field merely mentioning a credential term opting itself out of sanitization -- and the
/// tests below now pin both as fixed.
/// </summary>
public class InputSanitizationMiddlewareBodyShapeTests
{
    private static async Task<string> Run(string requestJson, string path = "/api/v1/custom-fields")
    {
        var captured = string.Empty;

        var middleware = new InputSanitizationMiddleware(
            next: async ctx =>
            {
                using var reader = new StreamReader(ctx.Request.Body, Encoding.UTF8);
                captured = await reader.ReadToEndAsync();
            },
            logger: NullLogger<InputSanitizationMiddleware>.Instance,
            options: new InputSanitizationOptions());

        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Post;
        context.Request.Path = path;
        context.Request.ContentType = "application/json";
        var bytes = Encoding.UTF8.GetBytes(requestJson);
        context.Request.Body = new MemoryStream(bytes);
        context.Request.ContentLength = bytes.Length;

        await middleware.InvokeAsync(context);
        return captured;
    }

    [Fact]
    public async Task It_strips_html_tags_from_string_values()
    {
        var body = await Run("""{"label":"<script>alert(1)</script>Hello"}""");

        using var doc = JsonDocument.Parse(body);
        doc.RootElement.GetProperty("label").GetString().Should().Be("alert(1)Hello");
    }

    [Fact]
    public async Task An_unterminated_tag_survives_because_the_pattern_requires_a_closing_bracket()
    {
        // Characterises the denylist's shape, not an endorsement of it: the regex is
        // <[^>]*>, so a "<" with no matching ">" is left intact. Harmless on its own, and the
        // reason a denylist is the wrong tool for storing real rich text.
        var body = await Run("""{"label":"a < b"}""");

        using var doc = JsonDocument.Parse(body);
        doc.RootElement.GetProperty("label").GetString().Should().Be("a < b");
    }

    [Theory]
    [InlineData("tokenHint")]
    [InlineData("secretQuestion")]
    [InlineData("passwordPolicyDescription")]
    [InlineData("tokenId")]
    [InlineData("passwordHash")]
    [InlineData("secretKey")]
    public async Task A_field_that_merely_mentions_a_credential_term_is_now_sanitized(string field)
    {
        // Was a bypass: the carve-out used a case-insensitive SUBSTRING match on the property name,
        // so anything merely mentioning password/secret/token opted itself out of sanitization by
        // name alone. Now the name must EQUAL or END WITH the term.
        //
        // The last three cases are the ones the narrower rule newly sanitizes. They are hashes,
        // GUIDs and base64 keys, so tag-stripping is a no-op on any valid value -- which is what
        // makes the suffix rule safe without enumerating fifty property names.
        var body = await Run($$"""{"{{field}}":"<script>alert(1)</script>"}""");

        using var doc = JsonDocument.Parse(body);
        doc.RootElement.GetProperty(field).GetString().Should().Be("alert(1)");
    }

    [Theory]
    [InlineData("password")]
    [InlineData("newPassword")]
    [InlineData("currentPassword")]
    [InlineData("confirmPassword")]
    [InlineData("token")]
    [InlineData("refreshToken")]
    [InlineData("accessToken")]
    [InlineData("secret")]
    [InlineData("clientSecret")]
    [InlineData("webhookSecret")]
    [InlineData("twoFactorSecret")]
    [InlineData("Password")]
    [InlineData("REFRESHTOKEN")]
    public async Task A_real_credential_still_reaches_the_handler_byte_for_byte(string field)
    {
        // The failure mode this protects against is not a security hole, it is users being unable to
        // log in: stripping <...> from a passphrase corrupts it silently.
        const string value = "p@ss<w>0rd!<script>";

        var body = await Run($$"""{"{{field}}":"{{value}}"}""");

        using var doc = JsonDocument.Parse(body);
        doc.RootElement.GetProperty(field).GetString().Should().Be(value);
    }

    [Fact]
    public async Task Numbers_reach_the_model_binder_as_JSON_strings_not_numbers()
    {
        // SanitizeJsonElement maps JsonValueKind.Number to element.GetRawText(), a C# string, and
        // the rebuilt body is serialized from Dictionary<string, object?> — so a number is
        // re-emitted quoted. Every JSON body this middleware rewrites reaches model binding with
        // its numbers retyped as strings.
        //
        // This is currently harmless, and the next test pins WHY, because the reason is not
        // obvious from reading either file.
        var body = await Run("""{"sortOrder":5,"amount":1234567890123456789,"rate":0.1}""");

        using var doc = JsonDocument.Parse(body);
        doc.RootElement.GetProperty("sortOrder").ValueKind.Should().Be(JsonValueKind.String);
        // GetRawText preserves the literal exactly, so no precision is lost on the way through —
        // a large integer does not become a double and a decimal keeps its digits.
        doc.RootElement.GetProperty("amount").GetString().Should().Be("1234567890123456789");
        doc.RootElement.GetProperty("rate").GetString().Should().Be("0.1");
    }

    [Fact]
    public void The_number_rewrite_is_survivable_only_because_MVC_binds_with_web_defaults()
    {
        // JsonSerializerDefaults.Web sets NumberHandling = AllowReadingFromString, which is the
        // single reason the quoted numbers above still bind to int/decimal properties. Anyone who
        // switches MVC to strict number handling, or who reads a request body with
        // JsonSerializerOptions.Default instead of the MVC options, breaks every numeric field on
        // every sanitized endpoint at once — and this test is where that shows up with a reason
        // attached, rather than as a wall of 400s.
        new Microsoft.AspNetCore.Mvc.JsonOptions().JsonSerializerOptions.NumberHandling
            .Should().HaveFlag(System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString);
    }

    [Fact]
    public async Task Booleans_and_nulls_keep_their_types()
    {
        var body = await Run("""{"isActive":true,"isGlobal":false,"note":null}""");

        using var doc = JsonDocument.Parse(body);
        doc.RootElement.GetProperty("isActive").ValueKind.Should().Be(JsonValueKind.True);
        doc.RootElement.GetProperty("isGlobal").ValueKind.Should().Be(JsonValueKind.False);
        doc.RootElement.GetProperty("note").ValueKind.Should().Be(JsonValueKind.Null);
    }

    // ── The HTML-bearing carve-out ────────────────────────────────────────────────────────────
    //
    // These replace a test that asserted the opposite. Until this change, "<p>Hello <b>Ahmed</b></p>"
    // reached the handler as "Hello Ahmed": every email body in the product lost its formatting
    // silently, and EmailHtmlSanitizer ran over a string from which every tag had already been
    // removed. The carve-out below is what makes the downstream allowlist sanitizer reachable, and
    // the two must stay together -- either alone is worse than neither.

    [Theory]
    [InlineData("/api/v1/leads/3f2504e0-4f89-11d3-9a0c-0305e82c3301/send-email", "bodyHtml")]
    [InlineData("/api/v1/leads/3f2504e0-4f89-11d3-9a0c-0305e82c3301/status", "emailBodyOverride")]
    [InlineData("/api/v1/emails/send", "body")]
    [InlineData("/api/v1/emails/send", "signatureHtml")]
    [InlineData("/api/v1/emails/send-bulk", "body")]
    public async Task An_html_bearing_field_on_its_own_route_keeps_its_markup(string path, string field)
    {
        const string html = "<p>Hello <b>Ahmed</b></p>";

        var body = await Run($$"""{"{{field}}":"{{html}}"}""", path);

        using var doc = JsonDocument.Parse(body);
        doc.RootElement.GetProperty(field).GetString().Should().Be(html);
    }

    [Theory]
    [InlineData("BodyHtml")]
    [InlineData("bodyhtml")]
    [InlineData("BODYHTML")]
    public async Task The_carve_out_matches_a_field_name_case_insensitively(string field)
    {
        // Found by mutation testing: every other carve-out test sends the exact casing declared in
        // HtmlBearingRoutes, so an ordinal comparer passed all of them. MVC binds JSON properties
        // case-insensitively, so a client sending "BodyHtml" reaches the same handler -- and under an
        // ordinal match its markup would be stripped while the handler still bound the field and
        // still called the allowlist sanitizer on an already-flattened string. Exactly the defect
        // this change set exists to remove, reintroduced for one spelling.
        const string html = "<p>Hello <b>Ahmed</b></p>";

        var body = await Run(
            $$"""{"{{field}}":"{{html}}"}""",
            path: "/api/v1/leads/3f2504e0-4f89-11d3-9a0c-0305e82c3301/send-email");

        using var doc = JsonDocument.Parse(body);
        doc.RootElement.GetProperty(field).GetString().Should().Be(html);
    }

    [Fact]
    public async Task The_carve_out_survives_an_api_version_bump()
    {
        // Paths are matched with the version segment removed, so a future /api/v2 route does not
        // silently lose the carve-out and start deleting email markup again.
        var body = await Run("""{"body":"<p>Hi</p>"}""", path: "/api/v2/emails/send");

        using var doc = JsonDocument.Parse(body);
        doc.RootElement.GetProperty("body").GetString().Should().Be("<p>Hi</p>");
    }

    [Fact]
    public async Task Every_other_field_on_a_carved_out_route_is_still_stripped()
    {
        // The carve-out is per field, not per route. A subject line has no reason to carry markup,
        // and nothing downstream sanitizes it.
        var body = await Run(
            """{"subject":"<script>alert(1)</script>Welcome","bodyHtml":"<p>Hi</p>"}""",
            path: "/api/v1/leads/3f2504e0-4f89-11d3-9a0c-0305e82c3301/send-email");

        using var doc = JsonDocument.Parse(body);
        doc.RootElement.GetProperty("subject").GetString().Should().Be("alert(1)Welcome");
        doc.RootElement.GetProperty("bodyHtml").GetString().Should().Be("<p>Hi</p>");
    }

    [Theory]
    [InlineData("/api/v1/notifications", "body")]
    [InlineData("/api/v1/work-items/x/notes", "body")]
    [InlineData("/api/v1/custom-fields", "bodyHtml")]
    public async Task The_same_field_name_on_an_unrelated_route_is_still_stripped(string path, string field)
    {
        // "body" is far too generic to carve out globally -- it appears on notifications, notes and
        // posts, none of which sanitize. Pairing the name with a route prefix is what makes the
        // carve-out narrow enough to be safe.
        var body = await Run($$"""{"{{field}}":"<script>alert(1)</script>"}""", path);

        using var doc = JsonDocument.Parse(body);
        doc.RootElement.GetProperty(field).GetString().Should().Be("alert(1)");
    }

    [Fact]
    public async Task An_excluded_path_reaches_the_handler_byte_for_byte()
    {
        const string raw = """{"label":"<b>kept</b>","sortOrder":5}""";

        var body = await Run(raw, path: "/api/v1/webhooks/stripe");

        body.Should().Be(raw);
    }
}

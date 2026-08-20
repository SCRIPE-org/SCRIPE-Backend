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
/// Written while carving out a path for rich text (P-3): before narrowing a global XSS guard it is
/// worth knowing precisely what that guard currently does, including to bodies nobody meant it to
/// rewrite.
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

    [Fact]
    public async Task A_field_whose_name_merely_contains_token_is_left_unsanitized()
    {
        // The password/secret/token carve-out is a case-insensitive SUBSTRING match on the property
        // name, so an innocuous field like "tokenHint" opts itself out of sanitization by name
        // alone. Recorded as a characterisation test, not fixed here.
        var body = await Run("""{"tokenHint":"<script>alert(1)</script>"}""");

        using var doc = JsonDocument.Parse(body);
        doc.RootElement.GetProperty("tokenHint").GetString().Should().Be("<script>alert(1)</script>");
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

    [Fact]
    public async Task An_email_body_loses_all_of_its_markup_before_any_handler_runs()
    {
        // The real route (POST /api/v1/leads/{id}/send-email) and the real property name
        // (SendLeadEmailRequest.BodyHtml), so this pins the actual product behaviour rather than my
        // reading of ExcludedPathPrefixes.
        //
        // Consequence: EmailHtmlSanitizer.Sanitize is applied to a string that has already had every
        // tag removed, at all six of its call sites. It has been dead defence since this middleware
        // shipped, and email bodies arrive at the mail transport with their formatting silently
        // deleted. That is a shipped functional defect, not a theoretical one, and it is the same
        // defect P-3 predicted for rich text.
        var body = await Run(
            """{"subject":"Welcome","bodyHtml":"<p>Hello <b>Ahmed</b></p>"}""",
            path: "/api/v1/leads/3f2504e0-4f89-11d3-9a0c-0305e82c3301/send-email");

        using var doc = JsonDocument.Parse(body);
        doc.RootElement.GetProperty("bodyHtml").GetString().Should().Be("Hello Ahmed");
    }

    [Fact]
    public async Task An_excluded_path_reaches_the_handler_byte_for_byte()
    {
        const string raw = """{"label":"<b>kept</b>","sortOrder":5}""";

        var body = await Run(raw, path: "/api/v1/webhooks/stripe");

        body.Should().Be(raw);
    }
}

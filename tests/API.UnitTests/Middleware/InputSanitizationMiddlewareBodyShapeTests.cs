using System.Text;
using System.Text.Json;
using API.Middleware;
using AstraFlow.Assertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace API.UnitTests.Middleware;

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
///
/// The final section covers the dotted form of a carve-out entry, added for RichText custom fields.
/// Those tests are mostly assertions that markup is STILL stripped: the risk on a route whose body is
/// keyed by user-chosen field names is not that the carve-out is missing, it is that the carve-out is
/// wider than intended, and a too-wide one passes every test that only checks the happy path.
///
/// LIVES IN API.UnitTests, NOT API.IntegrationTests, AND THAT IS LOAD-BEARING. It sat in
/// API.IntegrationTests first, where every one of these tests was dead: `scripe test` and
/// `scripe check` both append --filter "FullyQualifiedName!~API.IntegrationTests" when no Docker
/// daemon is running, so the whole project was skipped while both commands reported green. Mutating
/// the custom-fields carve-out entry from "values.*.html" to a bare "html" -- reopening the exact
/// stored-XSS hole the last section below exists to hold shut -- still passed the full suite. None of
/// these tests needs a container: Run() below builds a DefaultHttpContext by hand. Do not move this
/// file back, and do not add a Testcontainers or database dependency to anything in this project.
/// </summary>
public class InputSanitizationMiddlewareBodyShapeTests
{
    /// <summary>
    /// What one trip through the middleware did: whether the request got past it at all, the body the
    /// handler saw, and the response it wrote if it short-circuited instead.
    /// </summary>
    private sealed record Outcome(
        bool ReachedHandler,
        string HandlerBody,
        int StatusCode,
        string ResponseBody
    );

    /// <summary>
    /// The body the handler saw. Kept as the helper the original tests were written against; every
    /// one of them cares about exactly this and nothing else.
    /// </summary>
    private static async Task<string> Run(string requestJson, string path = "/api/v1/custom-fields")
    {
        return (await Invoke(requestJson, path)).HandlerBody;
    }

    private static async Task<Outcome> Invoke(
        string requestJson,
        string path = "/api/v1/custom-fields",
        string? contentType = "application/json",
        long? contentLength = null,
        bool omitContentLength = false,
        InputSanitizationOptions? options = null
    )
    {
        var reachedHandler = false;
        var handlerBody = string.Empty;

        var middleware = new InputSanitizationMiddleware(
            next: async ctx =>
            {
                reachedHandler = true;
                using var reader = new StreamReader(ctx.Request.Body, Encoding.UTF8);
                handlerBody = await reader.ReadToEndAsync();
            },
            logger: NullLogger<InputSanitizationMiddleware>.Instance,
            options: options ?? new InputSanitizationOptions()
        );

        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Post;
        context.Request.Path = path;
        context.Request.ContentType = contentType;
        var bytes = Encoding.UTF8.GetBytes(requestJson);
        context.Request.Body = new MemoryStream(bytes);

        // The size gate reads Content-Length, never the byte count, so a test may declare a length
        // that does not match the bytes. That is how the 10 MB default gets exercised without
        // allocating 10 MB: declare 10 MB + 1 and send four bytes. Kestrel enforces the declared
        // length in production, so a declared length is authoritative there rather than a hint.
        // omitContentLength models chunked transfer-encoding, where there is no header at all.
        context.Request.ContentLength = omitContentLength ? null : contentLength ?? bytes.Length;

        // DefaultHttpContext leaves Response.Body as Stream.Null, which discards writes silently.
        // Without this the 413 envelope below could not be read back, and a test asserting on it
        // would pass against a middleware that wrote nothing.
        var responseBody = new MemoryStream();
        context.Response.Body = responseBody;

        await middleware.InvokeAsync(context);

        return new Outcome(
            reachedHandler,
            handlerBody,
            context.Response.StatusCode,
            Encoding.UTF8.GetString(responseBody.ToArray())
        );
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
        new Microsoft.AspNetCore.Mvc.JsonOptions()
            .JsonSerializerOptions.NumberHandling.Should()
            .HaveFlag(System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString);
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
    [InlineData("/api/v1/emails/send", "body")]
    [InlineData("/api/v1/emails/send", "signatureHtml")]
    [InlineData("/api/v1/emails/send-bulk", "body")]
    [InlineData("/api/v1/emails/send-bulk", "signatureHtml")]
    public async Task An_html_bearing_field_on_its_own_route_keeps_its_markup(
        string path,
        string field
    )
    {
        const string html = "<p>Hello <b>Ahmed</b></p>";

        var body = await Run($$"""{"{{field}}":"{{html}}"}""", path);

        using var doc = JsonDocument.Parse(body);
        doc.RootElement.GetProperty(field).GetString().Should().Be(html);
    }

    [Theory]
    [InlineData("SignatureHtml")]
    [InlineData("signaturehtml")]
    [InlineData("SIGNATUREHTML")]
    public async Task The_carve_out_matches_a_field_name_case_insensitively(string field)
    {
        // Found by mutation testing: every other carve-out test sends the exact casing declared in
        // HtmlBearingRoutes, so an ordinal comparer passed all of them. MVC binds JSON properties
        // case-insensitively, so a client sending "SignatureHtml" reaches the same handler -- and under an
        // ordinal match its markup would be stripped while the handler still bound the field and
        // still called the allowlist sanitizer on an already-flattened string. Exactly the defect
        // this change set exists to remove, reintroduced for one spelling.
        const string html = "<p>Hello <b>Ahmed</b></p>";

        var body = await Run($$"""{"{{field}}":"{{html}}"}""", path: "/api/v1/emails/send");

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
            """{"subject":"<script>alert(1)</script>Welcome","body":"<p>Hi</p>"}""",
            path: "/api/v1/emails/send"
        );

        using var doc = JsonDocument.Parse(body);
        doc.RootElement.GetProperty("subject").GetString().Should().Be("alert(1)Welcome");
        doc.RootElement.GetProperty("body").GetString().Should().Be("<p>Hi</p>");
    }

    [Theory]
    [InlineData("/api/v1/notifications", "body")]
    [InlineData("/api/v1/work-items/x/notes", "body")]
    [InlineData("/api/v1/custom-fields", "bodyHtml")]
    public async Task The_same_field_name_on_an_unrelated_route_is_still_stripped(
        string path,
        string field
    )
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

    // ── The path-aware carve-out, for RichText custom fields ──────────────────────────────────
    //
    // A RichText field's value is an object with an "html" member, sanitized downstream by
    // HtmlAllowlistSanitizer.SanitizeRichText -- so that member has to survive this middleware, the
    // same bargain the email bodies above struck.
    //
    // The bare-name entry that bargain used is NOT safe here, and that is what these tests exist to
    // hold. This route's body is {"values": {"<fieldKey>": ...}}, field keys are validated only
    // ^[a-z][a-z0-9_]*$, and a bare name matches a property at any depth -- so a bare ["html"] would
    // be exempting a name any tenant admin can claim. A plain Text field keyed "html" would arrive as
    // a property literally named "html", skip stripping here, and land in a handler that sanitizes
    // nothing. Hence "values.*.html": the html MEMBER OF a field value, not a field named html.

    private const string ValuesRoute =
        "/api/v1/custom-fields/values/leads/3f2504e0-4f89-11d3-9a0c-0305e82c3301";

    private const string RichTextHtml = "<p>Hello <b>Ahmed</b></p>";

    [Fact]
    public async Task A_rich_text_fields_html_member_keeps_its_markup()
    {
        var body = await Run(
            """{"values":{"myField":{"html":"<p>Hello <b>Ahmed</b></p>"}}}""",
            ValuesRoute
        );

        using var doc = JsonDocument.Parse(body);
        doc.RootElement.GetProperty("values")
            .GetProperty("myField")
            .GetProperty("html")
            .GetString()
            .Should()
            .Be(RichTextHtml);
    }

    [Fact]
    public async Task A_custom_field_KEYED_html_is_still_stripped()
    {
        // THE COLLISION. "html" is a legal custom field key, so this body is what a tenant admin gets
        // by creating a plain Text field named "html" and typing into it. Under a bare ["html"]
        // carve-out its property name is also "html" and it would skip stripping entirely, with no
        // downstream sanitizer anywhere near it -- a stored-XSS sink handed out by naming convention.
        // The pattern has three segments and this path has two, so it does not match.
        var body = await Run(
            """{"values":{"html":"<script>alert(1)</script>Welcome"}}""",
            ValuesRoute
        );

        using var doc = JsonDocument.Parse(body);
        doc.RootElement.GetProperty("values")
            .GetProperty("html")
            .GetString()
            .Should()
            .Be("alert(1)Welcome");
    }

    [Fact]
    public async Task Another_member_of_a_field_value_object_is_still_stripped()
    {
        // The carve-out is the html member alone. Anything else a value object carries -- a file
        // name, a caption, a plain-text mirror -- has no allowlist sanitizer behind it.
        var body = await Run(
            """{"values":{"myField":{"notHtml":"<script>alert(1)</script>","html":"<p>Hi</p>"}}}""",
            ValuesRoute
        );

        using var doc = JsonDocument.Parse(body);
        var field = doc.RootElement.GetProperty("values").GetProperty("myField");
        field.GetProperty("notHtml").GetString().Should().Be("alert(1)");
        field.GetProperty("html").GetString().Should().Be("<p>Hi</p>");
    }

    [Fact]
    public async Task A_top_level_html_property_on_the_values_route_is_still_stripped()
    {
        // Nothing outside the values dictionary is covered. A sibling of "values" named "html" is a
        // property the route's own DTO does not even declare, and exempting it would be exempting an
        // arbitrary name on a real write path.
        var body = await Run(
            """{"html":"<script>alert(1)</script>","values":{"myField":{"html":"<p>Hi</p>"}}}""",
            ValuesRoute
        );

        using var doc = JsonDocument.Parse(body);
        doc.RootElement.GetProperty("html").GetString().Should().Be("alert(1)");
        doc.RootElement.GetProperty("values")
            .GetProperty("myField")
            .GetProperty("html")
            .GetString()
            .Should()
            .Be("<p>Hi</p>");
    }

    [Fact]
    public async Task The_wildcard_spans_exactly_one_segment_so_a_deeper_html_is_stripped()
    {
        // '*' is one segment, not "any depth". values.a.b.html is four segments deep and the pattern
        // is three, so the suffix compared is a.b.html and "values" fails against "a". A value object
        // is one level by design; anything deeper is a shape no handler produces, and guessing in its
        // favour would widen the exemption to arbitrary nesting.
        var body = await Run(
            """{"values":{"myField":{"nested":{"html":"<script>alert(1)</script>"}}}}""",
            ValuesRoute
        );

        using var doc = JsonDocument.Parse(body);
        doc.RootElement.GetProperty("values")
            .GetProperty("myField")
            .GetProperty("nested")
            .GetProperty("html")
            .GetString()
            .Should()
            .Be("alert(1)");
    }

    [Fact]
    public async Task An_array_index_contributes_no_path_segment()
    {
        // values.myField[0].html presents the same three segments as values.myField.html. A
        // collection's position is not a name, and a security rule keyed on ordinal position would be
        // both unreadable and trivially sidestepped by reordering.
        var body = await Run(
            """{"values":{"myField":[{"html":"<p>Hello <b>Ahmed</b></p>"}]}}""",
            ValuesRoute
        );

        using var doc = JsonDocument.Parse(body);
        doc.RootElement.GetProperty("values")
            .GetProperty("myField")[0]
            .GetProperty("html")
            .GetString()
            .Should()
            .Be(RichTextHtml);
    }

    [Fact]
    public async Task The_values_route_still_strips_every_other_field()
    {
        // A String custom field's value is a bare string under its key, and nothing sanitizes it.
        var body = await Run(
            """{"values":{"notes":"<script>alert(1)</script>Hi","rich":{"html":"<p>Hi</p>"}}}""",
            ValuesRoute
        );

        using var doc = JsonDocument.Parse(body);
        var values = doc.RootElement.GetProperty("values");
        values.GetProperty("notes").GetString().Should().Be("alert(1)Hi");
        values.GetProperty("rich").GetProperty("html").GetString().Should().Be("<p>Hi</p>");
    }

    [Theory]
    [InlineData("/api/v1/notifications")]
    [InlineData("/api/v1/custom-fields")]
    public async Task A_route_outside_the_list_strips_everything_including_html(string path)
    {
        // /api/v1/custom-fields is the definitions route, not .../values/ -- prefix matching is
        // StartsWith, so the shorter path does not inherit the longer one's carve-out.
        var body = await Run(
            """{"html":"<b>x</b>","values":{"myField":{"html":"<p>Hi</p>"}}}""",
            path
        );

        using var doc = JsonDocument.Parse(body);
        doc.RootElement.GetProperty("html").GetString().Should().Be("x");
        doc.RootElement.GetProperty("values")
            .GetProperty("myField")
            .GetProperty("html")
            .GetString()
            .Should()
            .Be("Hi");
    }

    // ── Regression guard for the two pre-existing bare-name entries ────────────────────────────

    [Theory]
    [InlineData("/api/v1/emails/send", "body")]
    [InlineData("/api/v1/emails/send", "signatureHtml")]
    [InlineData("/api/v1/emails/send-bulk", "body")]
    [InlineData("/api/v1/emails/send-bulk", "signatureHtml")]
    public async Task A_bare_name_entry_still_matches_at_any_nesting_depth(
        string path,
        string field
    )
    {
        // The point of this one is the nesting. Every other carve-out test sends the field at the root
        // of the body, so they would all still pass if bare names had been quietly re-specified as
        // "root-level only" while the dotted form was added. They are not: a bare name matches a leaf
        // property name at any depth, exactly as before, and this is the test that fails if that
        // changes. Wrapping an email body in an envelope object is a shape a client can send today.
        var body = await Run($$$"""{"draft":{"{{{field}}}":"{{{RichTextHtml}}}"}}""", path);

        using var doc = JsonDocument.Parse(body);
        doc.RootElement.GetProperty("draft")
            .GetProperty(field)
            .GetString()
            .Should()
            .Be(RichTextHtml);
    }

    // -- Which Content-Type counts as JSON ------------------------------------------------------
    //
    // The guard used to be contentType.Contains("application/json"), which was a general XSS bypass
    // rather than a nit. ASP.NET Core's default SystemTextJsonInputFormatter also accepts text/json
    // and the application/*+json structured suffix, and nothing in this solution replaces or narrows
    // the input formatters, so "Content-Type: text/json" bound the body exactly as application/json
    // would while skipping every strip below -- on every route in the API, not just the ones this
    // wave touched.

    [Theory]
    [InlineData("application/json")]
    [InlineData("application/json; charset=utf-8")]
    [InlineData("application/json;charset=utf-8")]
    [InlineData("APPLICATION/JSON")]
    [InlineData("text/json")]
    [InlineData("text/json; charset=utf-8")]
    [InlineData("application/vnd.example+json")]
    [InlineData("application/vnd.example+json; charset=utf-8")]
    [InlineData("application/merge-patch+json")]
    public async Task Every_media_type_MVC_binds_as_json_is_sanitized(string contentType)
    {
        var outcome = await Invoke(
            """{"label":"<script>alert(1)</script>Hello"}""",
            contentType: contentType
        );

        using var doc = JsonDocument.Parse(outcome.HandlerBody);
        doc.RootElement.GetProperty("label").GetString().Should().Be("alert(1)Hello");
    }

    [Fact]
    public async Task A_plus_json_suffix_under_text_is_sanitized_too_deliberately_looser_than_MVC()
    {
        // The formatter's suffix entry is application/*+json, so MVC would answer 415 to this one and
        // bind nothing. Sanitizing it anyway is the deliberate direction of the slack: being looser
        // than the binder wastes a rewrite on a request about to be rejected, while being stricter
        // than the binder is a bypass. Pinned so the looseness reads as chosen, not as an oversight.
        var outcome = await Invoke(
            """{"label":"<b>x</b>"}""",
            contentType: "text/vnd.example+json"
        );

        using var doc = JsonDocument.Parse(outcome.HandlerBody);
        doc.RootElement.GetProperty("label").GetString().Should().Be("x");
    }

    [Theory]
    [InlineData("multipart/form-data; boundary=----x")]
    [InlineData("application/x-www-form-urlencoded")]
    [InlineData("text/plain")]
    [InlineData("text/html")]
    [InlineData("application/octet-stream")]
    [InlineData("application/xml")]
    [InlineData("application/jsonx")]
    [InlineData("not a media type at all")]
    [InlineData(null)]
    public async Task A_non_json_content_type_still_reaches_the_handler_untouched(
        string? contentType
    )
    {
        // Multipart and form posts have to keep their raw body -- rewriting a file upload as JSON
        // would corrupt it. application/jsonx is here because the old substring test matched it and
        // sanitized a body MVC answers 415 to; parsing the header stops that, and nothing is lost
        // because an unbound body reaches no handler. Same reasoning for a header that will not parse.
        const string raw = """{"label":"<b>kept</b>"}""";

        var outcome = await Invoke(raw, contentType: contentType);

        outcome.ReachedHandler.Should().BeTrue();
        outcome.HandlerBody.Should().Be(raw);
    }

    // -- Over-size bodies are rejected, not waved through ---------------------------------------
    //
    // A body over MaxBodySize used to be passed through UNSANITIZED, justified by a comment saying
    // such bodies "may be file uploads". They cannot be: multipart is already gone by then, filtered
    // out by the content-type test above. So the skip only ever admitted large JSON, which made
    // "pad the request past the limit" a second, header-free way to switch tag-stripping off.

    [Fact]
    public void The_default_limit_is_ten_megabytes()
    {
        // Sized in InputSanitizationOptions.MaxBodySize against the largest legitimate JSON body in
        // the API. Pinned here because lowering it turns a legitimate custom-field save into a 413 and
        // raising it costs CPU on a body nothing needs to send.
        new InputSanitizationOptions()
            .MaxBodySize.Should()
            .Be(10_485_760);
    }

    [Fact]
    public async Task A_body_declaring_more_than_the_default_limit_is_rejected_with_413()
    {
        var outcome = await Invoke(
            """{"label":"<script>alert(1)</script>"}""",
            contentLength: 10_485_761
        );

        outcome.StatusCode.Should().Be(StatusCodes.Status413PayloadTooLarge);
        outcome.ReachedHandler.Should().BeFalse();
        outcome.ResponseBody.Should().Contain("REQUEST_BODY_TOO_LARGE");
    }

    [Fact]
    public async Task An_over_size_body_never_reaches_the_handler_unsanitized()
    {
        // The regression proper. Under the old code this exact request arrived at the handler with
        // its script tag intact; the assertion that matters is ReachedHandler, not the status code.
        var options = new InputSanitizationOptions { MaxBodySize = 8 };

        var outcome = await Invoke("""{"label":"<script>alert(1)</script>"}""", options: options);

        outcome.ReachedHandler.Should().BeFalse();
        outcome.HandlerBody.Should().BeEmpty();
    }

    [Fact]
    public async Task A_body_exactly_at_the_limit_is_sanitized_not_rejected()
    {
        // The comparison is strictly greater-than, so the limit itself is an accepted size. An
        // off-by-one here would reject the largest body the option claims to allow.
        const string body = """{"label":"<b>x</b>"}""";
        var options = new InputSanitizationOptions
        {
            MaxBodySize = Encoding.UTF8.GetByteCount(body),
        };

        var outcome = await Invoke(body, options: options);

        outcome.StatusCode.Should().Be(StatusCodes.Status200OK);
        using var doc = JsonDocument.Parse(outcome.HandlerBody);
        doc.RootElement.GetProperty("label").GetString().Should().Be("x");
    }

    [Fact]
    public async Task A_chunked_body_with_no_content_length_is_sanitized_rather_than_rejected()
    {
        // Chunked transfer-encoding sends no Content-Length, so the gate compares null and falls
        // through to sanitize whatever the size turns out to be. That is the safe direction and is
        // deliberate: an unknown length is not evidence of a small body, and skipping would hand the
        // bypass straight back. It does mean a hostile client can make this middleware parse a body
        // far larger than the limit, bounded only by Kestrel's MaxRequestBodySize.
        var options = new InputSanitizationOptions { MaxBodySize = 4 };

        var outcome = await Invoke(
            """{"label":"<script>alert(1)</script>"}""",
            omitContentLength: true,
            options: options
        );

        outcome.StatusCode.Should().Be(StatusCodes.Status200OK);
        using var doc = JsonDocument.Parse(outcome.HandlerBody);
        doc.RootElement.GetProperty("label").GetString().Should().Be("alert(1)");
    }

    [Fact]
    public async Task An_over_size_body_on_an_excluded_path_is_not_rejected()
    {
        // Ordering, and it is load-bearing. The excluded-path test runs BEFORE the size gate, so a
        // webhook still gets its raw body and a large Stripe event does not start answering 413 to
        // Stripe. Reversing those two checks would break HMAC verification on every webhook.
        const string raw = """{"label":"<b>kept</b>","sortOrder":5}""";
        var options = new InputSanitizationOptions { MaxBodySize = 4 };

        var outcome = await Invoke(raw, path: "/api/v1/webhooks/stripe", options: options);

        outcome.StatusCode.Should().Be(StatusCodes.Status200OK);
        outcome.ReachedHandler.Should().BeTrue();
        outcome.HandlerBody.Should().Be(raw);
    }

    [Fact]
    public async Task An_over_size_multipart_upload_is_not_rejected()
    {
        // Same ordering point for the content-type test: a 50 MB video upload must not meet a 413
        // from a middleware that was never going to read it.
        const string raw = "----x not json at all ----x--";
        var options = new InputSanitizationOptions { MaxBodySize = 4 };

        var outcome = await Invoke(
            raw,
            contentType: "multipart/form-data; boundary=----x",
            options: options
        );

        outcome.StatusCode.Should().Be(StatusCodes.Status200OK);
        outcome.ReachedHandler.Should().BeTrue();
        outcome.HandlerBody.Should().Be(raw);
    }

    // -- A recorded hole, NOT a guarantee -------------------------------------------------------

    [Theory]
    [InlineData("token")]
    [InlineData("password")]
    [InlineData("secret")]
    [InlineData("api_secret")]
    [InlineData("client_secret")]
    [InlineData("reset_token")]
    public async Task RECORDED_HOLE_a_custom_field_keyed_like_a_credential_skips_stripping(
        string key
    )
    {
        // NOT AN ENDORSEMENT. This is the same collision the carve-out above closed for the field key
        // "html", still open three screens away in IsCredentialField: that rule matches the LEAF
        // property name at any depth on every route, and custom field keys are validated only
        // ^[a-z][a-z0-9_]*$, so all six names below are keys a tenant admin can create. A plain Text
        // field so keyed skips tag-stripping here and reaches a handler that sanitizes nothing.
        //
        // Deliberately not fixed in the same change as the HTML carve-out. Narrowing the credential
        // rule touches live authentication request bodies, where the failure mode is a corrupted
        // passphrase and a user locked out -- worse than this sink and invisible to tests. The
        // eventual fix is the same path-aware shape "values.*.html" uses; when it lands, this test
        // flips to asserting "alert(1)Welcome" and the paragraph on IsCredentialField comes out.
        const string payload = "<script>alert(1)</script>Welcome";

        var body = await Run($$$"""{"values":{"{{{key}}}":"{{{payload}}}"}}""", ValuesRoute);

        using var doc = JsonDocument.Parse(body);
        doc.RootElement.GetProperty("values").GetProperty(key).GetString().Should().Be(payload);
    }
}

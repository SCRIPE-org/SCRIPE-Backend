using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace API.Middleware;

/// <summary>
/// Configuration options for input sanitization middleware.
/// </summary>
public class InputSanitizationOptions
{
    /// <summary>
    /// Path prefixes to exclude from sanitization (e.g., webhook endpoints
    /// that need raw payloads for HMAC signature verification).
    /// </summary>
    public string[] ExcludedPathPrefixes { get; set; } =
    [
        "/api/v1/webhooks/", // Webhook payloads need raw body for HMAC
        "/api/stripe-webhooks", // Stripe standard webhook — raw body required for HMAC
        "/api/stripe-connect-webhooks", // Stripe Connect webhook — raw body required for HMAC
        "/api/paymob-webhooks", // Paymob webhook — raw body required for HMAC-SHA512
        "/api/paypal-webhooks", // PayPal webhook — raw body required for signature verification
        "/connect/", // OpenIddict OIDC endpoints handle their own validation
    ];

    /// <summary>
    /// Fields that legitimately carry HTML, scoped to the routes that accept them.
    ///
    /// A field named here passes through with its markup intact, because a downstream handler
    /// sanitizes it with an allowlist that is strictly stronger than the tag-stripping this
    /// middleware does. Every other field on the same route is still stripped.
    ///
    /// THIS LIST IS A CONTRACT. Adding an entry removes this middleware's protection from that
    /// field, so an entry is only correct when the owning handler calls
    /// <c>HtmlAllowlistSanitizer</c> (or an equally closed allowlist) on it. The email and custom
    /// field entries below map to the allowlist sanitizer call sites in SendBulkEmailCommand,
    /// SendManualEmailCommand, and RichTextValueTypeHandler.
    ///
    /// Scoped by route as well as by name because the field names are too generic to trust globally:
    /// "body" appears on notifications, notes and posts, none of which sanitize.
    ///
    /// Paths are matched with the API version segment removed, so an entry keyed "/api/emails/"
    /// matches "/api/v1/emails/send" and any future "/api/v2/emails/send". That differs from
    /// <see cref="ExcludedPathPrefixes"/> above, which matches the raw path and pins its version
    /// literally -- left as it was rather than quietly widening a webhook carve-out.
    ///
    /// A field name may be a bare name or a dotted path -- see <see cref="HtmlBearingRoute"/> for
    /// the matching rule. Bare names are the older and blunter form; prefer a dotted path on any
    /// route whose body is keyed by user-supplied names, for the reason spelled out on the
    /// custom-fields entry below.
    /// </summary>
    public HtmlBearingRoute[] HtmlBearingRoutes { get; set; } =
    [
        // POST /api/v1/emails/send and /send-bulk -- SendManualEmailCommand.Body/SignatureHtml and
        // SendBulkEmailCommand.Body/SignatureHtml, both sanitized in their handlers.
        new("/api/emails/", ["body", "signatureHtml"]),
        // PUT /api/v1/custom-fields/values/{entityTypeKey}/{ownerId} -- the "html" member of a
        // RichText field's value object, sanitized by the RichText value-type handler through
        // HtmlAllowlistSanitizer.SanitizeRichText.
        //
        // The path form is load-bearing, not stylistic. This body is
        // {"values": {"<fieldKey>": ...}} and a field key is only validated
        // ^[a-z][a-z0-9_]*$ -- so "html" is a legal key that any tenant admin can create. A bare
        // ["html"] entry matches a property name at ANY depth, which would hand a plain Text field
        // keyed "html" the same exemption: its value would arrive at "values"."html" as a raw
        // property named "html", skip tag-stripping here, and reach a handler that does no
        // sanitizing at all. "values.*.html" pins the exemption to the html MEMBER OF a field's
        // value object and leaves the field-keyed-"html" case fully stripped.
        new("/api/custom-fields/values/", ["values.*.html"]),
    ];

    /// <summary>
    /// Largest JSON request body this middleware will sanitize, in bytes. A body declaring a
    /// Content-Length above it is REJECTED with 413 on any route not covered by
    /// <see cref="ExcludedPathPrefixes"/>.
    ///
    /// <para>
    /// It used to be 1 MB and an over-size body was passed through UNSANITIZED, with a comment
    /// claiming those bodies "may be file uploads". That claim was false: multipart is already gone by
    /// the time this is read, filtered out by the JSON content-type test above it, so the skip only
    /// ever admitted large JSON. What it actually bought was a second, header-free way to turn
    /// tag-stripping off on every route: pad the request past 1 MB.
    /// </para>
    ///
    /// <para>
    /// 10 MB, not 1 MB, because rejecting at 1 MB would have broken a legitimate save. The largest
    /// validator-bounded JSON body in the API is a bulk email at roughly 230 KB (500 recipients x 200
    /// chars, a 100,000-char body, a 10,000-char signature, 50 CC and 50 BCC). The unbounded one is
    /// PUT /api/v1/custom-fields/values/..., whose "values" dictionary has no count cap: a RichText
    /// field's raw input is capped at 50,000 chars by RichTextValueTypeHandler, and the number of
    /// fields a tenant may define comes from the "CustomFields.Fields.MaxPerTenant" entitlement limit,
    /// which EditionSeeder seeds as -1 (unlimited) on the top edition. So about 21 maxed-out RichText
    /// fields in one save clear 1 MB, and about 210 clear 10 MB. 10 MB puts the rejection an order of
    /// magnitude past any body a real form produces while still being an order of magnitude under
    /// Kestrel's 55 MB MaxRequestBodySize, which exists for the 50 MB video upload and not for JSON.
    /// </para>
    ///
    /// <para>
    /// What this does NOT close: a chunked request sends no Content-Length, so the comparison is
    /// false and the body is sanitized whatever its size, bounded only by Kestrel. That is the safe
    /// direction for XSS and is left as is; the cost is that a hostile client can still make this
    /// middleware parse a body far larger than 10 MB.
    /// </para>
    /// </summary>
    public long MaxBodySize { get; set; } = 10_485_760; // 10 MB
}

/// <summary>
/// One route prefix plus the field names on it that carry HTML by design.
/// See <see cref="InputSanitizationOptions.HtmlBearingRoutes"/> for the contract this implies.
/// </summary>
/// <param name="PathPrefix">Version-stripped path prefix, e.g. "/api/emails/".</param>
/// <param name="FieldNames">
/// JSON property names, matched case-insensitively, in one of two forms.
///
/// <para>
/// A name with NO '.' matches that property name at any nesting depth -- the original and blunter
/// form, kept byte-for-byte compatible so the email and lead entries did not have to be re-reasoned
/// when the path form arrived. It is the right form only where the enclosing shape is fixed by a DTO
/// and no property name on the route is chosen by a user.
/// </para>
///
/// <para>
/// A name CONTAINING '.' is a suffix pattern over the stack of enclosing property names, most
/// distant first, with '*' matching exactly one segment. Array indices contribute no segment, so
/// "items.*.html" matches items[3].myField.html. Suffix rather than anchored-at-the-root, so a body
/// wrapped in an envelope by a future client does not silently lose its carve-out; the trade is that
/// a pattern is not pinned to the top of the body, which is why every segment before the wildcard
/// should be a name the DTO fixes.
/// </para>
///
/// <para>
/// Use the path form on any route whose body is keyed by user-supplied names. A bare name there
/// exempts every property that happens to share it, and "matches at any depth" means a user who can
/// choose a key can choose the exempt one.
/// </para>
/// </param>
/// <summary>
/// Represents the HtmlBearingRoute type.
/// </summary>
public sealed record HtmlBearingRoute(string PathPrefix, string[] FieldNames);

/// <summary>
/// S0.18: Backend input sanitization middleware.
///
/// Strips HTML tags from all string values in JSON request bodies.
/// This provides defense-in-depth against XSS — even if the frontend
/// fails to sanitize, the backend will strip dangerous HTML.
///
/// Strategy:
/// - Skips GET, HEAD, OPTIONS (no body)
/// - Only processes bodies MVC binds as JSON: application/json, text/json, and the +json structured
///   suffix. See <see cref="IsJsonContentType"/>. Everything else, FormData and multipart file
///   uploads included, is skipped.
/// - Skips excluded paths (e.g., webhooks that need raw payloads)
/// - Rejects a JSON body over <see cref="InputSanitizationOptions.MaxBodySize"/> with 413 rather than
///   letting it through unsanitized
/// - Recursively walks the JSON tree and strips HTML tags from string values, except the two
///   carve-outs in <see cref="SanitizeObject"/>: credential-named fields
///   (<see cref="IsCredentialField"/>) and the fields declared in
///   <see cref="InputSanitizationOptions.HtmlBearingRoutes"/>
/// </summary>
public sealed partial class InputSanitizationMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<InputSanitizationMiddleware> _logger;
    private readonly InputSanitizationOptions _options;

    // Matches HTML tags: <script>, </div>, <img onerror="...">, etc.
    private static readonly System.Text.RegularExpressions.Regex HtmlTagRegex = MyRegex();

    // "/api/v1/", "/api/v2.1/" -> "/api/", so HtmlBearingRoutes entries need no version literal.
    private static readonly System.Text.RegularExpressions.Regex ApiVersionSegment = MyRegex1();

    private static readonly string[] CredentialFieldSuffixes = ["password", "secret", "token"];

    /// <summary>
    /// <see cref="InputSanitizationOptions.HtmlBearingRoutes"/> with each route's field names already
    /// compiled into a matcher. Built once here rather than per request because the options are
    /// configuration that cannot change after the pipeline is built, and the old per-request
    /// <c>ToHashSet</c> was pure repeated work on every non-GET request in the process.
    /// </summary>
    private readonly (string PathPrefix, HtmlBearingFields Fields)[] _htmlBearingRoutes;

    public InputSanitizationMiddleware(
        RequestDelegate next,
        ILogger<InputSanitizationMiddleware> logger,
        InputSanitizationOptions options
    )
    {
        _next = next;
        _logger = logger;
        _options = options;
        _htmlBearingRoutes = options
            .HtmlBearingRoutes.Select(route =>
                (route.PathPrefix, HtmlBearingFields.Compile(route.FieldNames))
            )
            .ToArray();
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var method = context.Request.Method;

        // Skip safe methods (no body to sanitize)
        if (
            HttpMethods.IsGet(method)
            || HttpMethods.IsHead(method)
            || HttpMethods.IsOptions(method)
        )
        {
            await _next(context);
            return;
        }

        // Skip anything MVC will not bind as JSON (form posts, file uploads, raw bodies).
        if (!IsJsonContentType(context.Request.ContentType))
        {
            await _next(context);
            return;
        }

        // Skip excluded paths
        var path = context.Request.Path.Value ?? "";
        foreach (var prefix in _options.ExcludedPathPrefixes)
        {
            if (path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                await _next(context);
                return;
            }
        }

        // An over-size JSON body is REJECTED, not waved through. Skipping it, as this used to do,
        // made "pad the request past the limit" a header-free way to turn sanitization off on every
        // route at once. Rejecting is also the cheaper branch: nothing is parsed. See
        // InputSanitizationOptions.MaxBodySize for how the limit was sized and what it cannot cover.
        //
        // A null ContentLength (chunked transfer-encoding) compares false here and therefore falls
        // through to be sanitized. That is the safe direction and is deliberate: an unknown length is
        // not evidence of a small body, but sanitizing costs at most CPU, whereas skipping would hand
        // back the bypass. Kestrel's MaxRequestBodySize (see HostConfiguration.cs) is what bounds the
        // read in that case.
        if (context.Request.ContentLength > _options.MaxBodySize)
        {
            _logger.LogWarning(
                "Input sanitization rejected an over-size JSON body: {ContentLength} bytes on "
                    + "{Method} {Path}, limit {MaxBodySize} bytes.",
                context.Request.ContentLength,
                method,
                path,
                _options.MaxBodySize
            );

            context.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync(
                """{"statusCode":413,"errorCode":"REQUEST_BODY_TOO_LARGE","message":"JSON request body is too large."}"""
            );
            return;
        }

        // Read and sanitize the body
        context.Request.EnableBuffering();
        var bodyText = await new StreamReader(context.Request.Body, Encoding.UTF8).ReadToEndAsync();
        context.Request.Body.Position = 0;

        if (string.IsNullOrWhiteSpace(bodyText))
        {
            await _next(context);
            return;
        }

        try
        {
            using var doc = JsonDocument.Parse(bodyText);
            var htmlBearingFields = HtmlBearingFieldsFor(path);

            // One list for the whole tree, pushed and popped as the walk descends, so a dotted
            // carve-out pattern can be matched without joining a path string per property.
            var propertyPath = new List<string>();

            var sanitizedJson = SanitizeJsonElement(
                doc.RootElement,
                htmlBearingFields,
                propertyPath
            );

            if (sanitizedJson != null)
            {
                var sanitizedBytes = JsonSerializer.SerializeToUtf8Bytes(sanitizedJson);
                context.Request.Body = new MemoryStream(sanitizedBytes);
                context.Request.ContentLength = sanitizedBytes.Length;
            }
            else
            {
                // Reset stream position for downstream
                context.Request.Body.Position = 0;
            }
        }
        catch (JsonException)
        {
            // Not valid JSON — let downstream handle the error
            context.Request.Body.Position = 0;
        }

        await _next(context);
    }

    /// <summary>
    /// True for a Content-Type that MVC will hand to a JSON input formatter, and therefore for a body
    /// whose strings reach a handler and must be stripped first.
    ///
    /// <para>
    /// The three accepted forms are the ones <c>SystemTextJsonInputFormatter</c> declares:
    /// <c>application/json</c>, <c>text/json</c>, and the <c>+json</c> structured suffix
    /// (<c>application/vnd.example+json</c>). Nothing in this solution replaces or restricts the
    /// input formatters -- <c>ServiceExtensions.AddControllers</c> configures filters, conventions and
    /// serializer options only, and the only <c>[Consumes]</c> attributes in the solution are the
    /// seven that pin a multipart action to <c>multipart/form-data</c> -- so all three JSON forms are
    /// live on every JSON route.
    /// </para>
    ///
    /// <para>
    /// This replaced a <c>contentType.Contains("application/json")</c> substring test, which was a
    /// general XSS bypass rather than a nit: <c>Content-Type: text/json</c> skipped tag-stripping on
    /// EVERY route while MVC still bound the body exactly as it would have for
    /// <c>application/json</c>. Parsing the header also fixes the mirror-image sloppiness, where
    /// <c>application/jsonx</c> matched the substring and was sanitized despite MVC rejecting it 415.
    /// </para>
    ///
    /// <para>
    /// Deliberately a superset of what MVC binds today, in one respect: a <c>+json</c> suffix is
    /// honoured under any type, so <c>text/vnd.example+json</c> is treated as JSON even though the
    /// formatter's <c>application/*+json</c> entry would not match it. Being LOOSER than the binder
    /// costs a rewrite of a body that is about to be rejected 415; being STRICTER than the binder is
    /// an XSS bypass. Where the two failure modes are that lopsided, err loose.
    /// </para>
    ///
    /// <para>
    /// A header that will not parse at all returns false. That is consistent rather than a hole: MVC
    /// resolves a formatter from the same parsed media type, so an unparseable Content-Type binds
    /// nothing and reaches no handler.
    /// </para>
    /// </summary>
    private static bool IsJsonContentType(string? contentType)
    {
        if (string.IsNullOrEmpty(contentType))
        {
            return false;
        }

        // Parses rather than pattern-matches, so parameters ("; charset=utf-8"), casing and
        // whitespace are handled by the same code MVC's own content negotiation uses.
        if (
            !Microsoft.Net.Http.Headers.MediaTypeHeaderValue.TryParse(
                contentType,
                out var mediaType
            ) || mediaType is null
        )
        {
            return false;
        }

        // "application/json" and "text/json" -> SubTypeWithoutSuffix "json", empty Suffix.
        // "application/vnd.example+json"     -> SubTypeWithoutSuffix "vnd.example", Suffix "json".
        return mediaType.SubTypeWithoutSuffix.Equals("json", StringComparison.OrdinalIgnoreCase)
            || mediaType.Suffix.Equals("json", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Recursively sanitize a JSON element, stripping HTML tags from strings.
    /// Returns null if no sanitization was needed (optimization).
    /// </summary>
    /// <param name="element">The element to sanitize.</param>
    /// <param name="htmlBearingFields">The carve-out in force for this request's route.</param>
    /// <param name="propertyPath">
    /// Names of the enclosing properties, outermost first, for the element being visited. Mutated in
    /// place by the walk below; a caller passes an empty list and gets it back empty.
    /// </param>
    private object? SanitizeJsonElement(
        JsonElement element,
        HtmlBearingFields htmlBearingFields,
        List<string> propertyPath
    )
    {
        return element.ValueKind switch
        {
            JsonValueKind.Object => SanitizeObject(element, htmlBearingFields, propertyPath),
            JsonValueKind.Array => SanitizeArray(element, htmlBearingFields, propertyPath),
            JsonValueKind.String => StripHtmlTags(element.GetString() ?? ""),
            JsonValueKind.Number => element.GetRawText(),
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Null => null,
            _ => element.GetRawText(),
        };
    }

    private Dictionary<string, object?> SanitizeObject(
        JsonElement element,
        HtmlBearingFields htmlBearingFields,
        List<string> propertyPath
    )
    {
        var result = new Dictionary<string, object?>();
        foreach (var prop in element.EnumerateObject())
        {
            propertyPath.Add(prop.Name);
            try
            {
                // A credential must not be rewritten -- stripping <...> from a password corrupts it
                // and the user is told their credentials are wrong. See IsCredentialField for why the
                // rule is a suffix match rather than the substring match it used to be, AND for the
                // hole that match still leaves: it is keyed on the leaf name alone, so on a route
                // whose body is keyed by user-chosen names -- the custom-fields values route -- a
                // field keyed "token" or "client_secret" claims the exemption for itself.
                //
                // A field that carries HTML by design is passed through for the same reason -- an
                // allowlist sanitizer downstream owns it. The match is against the whole enclosing
                // path, not the leaf name alone, because on a route whose body is keyed by
                // user-chosen field names a leaf-name match is something a user can aim at. See
                // InputSanitizationOptions.HtmlBearingRoutes.
                if (IsCredentialField(prop.Name) || htmlBearingFields.Matches(propertyPath))
                {
                    result[prop.Name] =
                        prop.Value.ValueKind == JsonValueKind.String
                            ? prop.Value.GetString()
                            : SanitizeJsonElement(prop.Value, htmlBearingFields, propertyPath);
                    continue;
                }

                result[prop.Name] = SanitizeJsonElement(
                    prop.Value,
                    htmlBearingFields,
                    propertyPath
                );
            }
            finally
            {
                propertyPath.RemoveAt(propertyPath.Count - 1);
            }
        }
        return result;
    }

    private List<object?> SanitizeArray(
        JsonElement element,
        HtmlBearingFields htmlBearingFields,
        List<string> propertyPath
    )
    {
        var result = new List<object?>();
        foreach (var item in element.EnumerateArray())
        {
            // No push here: an array index is not a property name, so items[3].html and items.html
            // present the same path to a carve-out pattern. Deliberate -- a collection's position
            // carries no meaning a security rule should depend on.
            result.Add(SanitizeJsonElement(item, htmlBearingFields, propertyPath));
        }
        return result;
    }

    /// <summary>
    /// True for a field whose value must reach the handler byte-for-byte because it is a credential.
    ///
    /// <para>
    /// The name must EQUAL or END WITH one of the three terms, not merely contain it. The previous
    /// substring rule opted far more out of sanitization than it meant to: a field called
    /// <c>tokenHint</c>, <c>secretQuestion</c> or <c>passwordPolicyDescription</c> carried its script
    /// tag straight through, purely because of what it was named.
    /// </para>
    ///
    /// <para>
    /// A suffix rule was chosen over a hand-enumerated list of names. The codebase has more than
    /// fifty properties whose names contain these terms, and an incomplete allowlist would start
    /// corrupting a real credential -- which surfaces as users being unable to log in, not as a
    /// failing test. The suffix rule needs no enumeration and cannot go stale as DTOs are added.
    /// </para>
    ///
    /// <para>
    /// Where the narrower rule now sanitizes something it previously skipped -- <c>passwordHash</c>,
    /// <c>tokenId</c>, <c>secretKey</c>, <c>setupTokenHash</c> -- the values are hashes, GUIDs or
    /// base64/alphanumeric keys, so tag-stripping is a no-op on them. Nothing in that set can contain
    /// a "&lt;...&gt;" sequence and still be valid.
    /// </para>
    ///
    /// <para>
    /// KNOWN HOLE, RECORDED RATHER THAN FIXED HERE. This rule is NAME-based and route-blind: it tests
    /// the LEAF property name at any depth, on every route. That is aimable on any route whose body is
    /// keyed by names a user supplies. Custom field keys are validated only
    /// <c>^[a-z][a-z0-9_]*$</c>, so <c>token</c>, <c>password</c>, <c>secret</c>, <c>api_secret</c>,
    /// <c>client_secret</c> and <c>reset_token</c> are all legal keys -- and a plain Text field so
    /// keyed arrives at PUT /api/v1/custom-fields/values/... as a property with that name, is exempted
    /// here, and reaches a handler that sanitizes nothing. Pinned by
    /// <c>RECORDED_HOLE_a_custom_field_keyed_like_a_credential_skips_stripping</c> in
    /// InputSanitizationMiddlewareBodyShapeTests, which documents the behaviour and does not bless it.
    /// </para>
    ///
    /// <para>
    /// It is the same collision <see cref="InputSanitizationOptions.HtmlBearingRoutes"/> reasoned
    /// about for the field key "html" and closed with a path-aware pattern, and the eventual fix is
    /// the same shape: scope the exemption to a path, not to a leaf name. It is NOT done here on
    /// purpose. Narrowing this rule touches live authentication request bodies, where the failure mode
    /// is a corrupted passphrase and a user who cannot log in -- worse than the stored-XSS sink above,
    /// and invisible to tests. It needs its own change with its own tests over the real auth DTOs.
    /// </para>
    /// </summary>
    private static bool IsCredentialField(string name)
    {
        foreach (var term in CredentialFieldSuffixes)
        {
            if (
                name.Equals(term, StringComparison.OrdinalIgnoreCase)
                || name.EndsWith(term, StringComparison.OrdinalIgnoreCase)
            )
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Resolves the HTML-bearing field matcher for a request path, with the API version segment
    /// removed so a future /api/v2/... route is covered without a second entry.
    /// </summary>
    private HtmlBearingFields HtmlBearingFieldsFor(string path)
    {
        var normalised = ApiVersionSegment.Replace(path, "/api/");

        foreach (var (pathPrefix, fields) in _htmlBearingRoutes)
        {
            if (normalised.StartsWith(pathPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return fields;
            }
        }

        return HtmlBearingFields.None;
    }

    /// <summary>
    /// One route's <see cref="HtmlBearingRoute.FieldNames"/> in matchable form: the bare names, which
    /// match a leaf property name at any depth, and the dotted patterns, which match a suffix of the
    /// stack of enclosing property names.
    ///
    /// <para>
    /// Split at construction rather than at match time so the per-property hot path is a hash lookup
    /// plus a walk over however few patterns the route declares -- today at most one -- and so a
    /// malformed pattern is a startup-shaped problem rather than a per-request one.
    /// </para>
    /// </summary>
    private sealed class HtmlBearingFields
    {
        /// <summary>Matches a single path segment, whatever it is named.</summary>
        private const string SegmentWildcard = "*";

        /// <summary>
        /// The carve-out for every route not named in
        /// <see cref="InputSanitizationOptions.HtmlBearingRoutes"/>: nothing is exempt.
        /// </summary>
        public static readonly HtmlBearingFields None = Compile([]);

        private readonly HashSet<string> _anyDepthNames;
        private readonly string[][] _pathPatterns;

        private HtmlBearingFields(HashSet<string> anyDepthNames, string[][] pathPatterns)
        {
            _anyDepthNames = anyDepthNames;
            _pathPatterns = pathPatterns;
        }

        /// <summary>
        /// Sorts a route's declared field names into the two matching forms. A name is a dotted path
        /// if and only if it contains '.', which is unambiguous: '.' cannot appear in a JSON property
        /// name that any DTO in this codebase binds, nor in a custom field key
        /// (validated ^[a-z][a-z0-9_]*$).
        /// </summary>
        public static HtmlBearingFields Compile(IReadOnlyList<string> fieldNames)
        {
            var anyDepthNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var pathPatterns = new List<string[]>();

            foreach (var fieldName in fieldNames)
            {
                if (fieldName.Contains('.'))
                {
                    pathPatterns.Add(fieldName.Split('.'));
                }
                else
                {
                    anyDepthNames.Add(fieldName);
                }
            }

            return new HtmlBearingFields(anyDepthNames, pathPatterns.ToArray());
        }

        /// <summary>
        /// True when the property at the end of <paramref name="propertyPath"/> is exempt from
        /// tag-stripping on this route.
        /// </summary>
        /// <param name="propertyPath">
        /// Enclosing property names, outermost first, the last entry being the property under test.
        /// </param>
        public bool Matches(List<string> propertyPath)
        {
            if (propertyPath.Count == 0)
            {
                return false;
            }

            if (_anyDepthNames.Contains(propertyPath[^1]))
            {
                return true;
            }

            foreach (var pattern in _pathPatterns)
            {
                if (MatchesSuffix(pattern, propertyPath))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool MatchesSuffix(string[] pattern, List<string> propertyPath)
        {
            // A pattern longer than the path cannot match, which is what keeps "values.*.html" off
            // the two-segment path values.html -- the collision case a bare ["html"] would let
            // through, since a custom field may legally be keyed "html".
            if (pattern.Length > propertyPath.Count)
            {
                return false;
            }

            var offset = propertyPath.Count - pattern.Length;
            for (var i = 0; i < pattern.Length; i++)
            {
                if (pattern[i] == SegmentWildcard)
                {
                    continue;
                }

                if (
                    !string.Equals(
                        pattern[i],
                        propertyPath[offset + i],
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>
    /// Strip HTML tags from a string value.
    /// Uses regex to remove tags while preserving text content.
    /// </summary>
    private static string StripHtmlTags(string input)
    {
        if (string.IsNullOrEmpty(input))
            return input;

        // Only process if the string actually contains something that looks like HTML
        if (!input.Contains('<'))
            return input;

        return HtmlTagRegex.Replace(input, string.Empty);
    }

    [GeneratedRegex(@"<[^>]*>", RegexOptions.Compiled)]
    private static partial Regex MyRegex();

    [GeneratedRegex(
        @"^/api/v[0-9]+(\.[0-9]+)?/",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        "en-US"
    )]
    private static partial Regex MyRegex1();
}

/// <summary>
/// Extension methods for Input Sanitization middleware registration.
/// </summary>
public static class InputSanitizationMiddlewareExtensions
{
    /// <summary>
    /// S0.18: Register input sanitization middleware.
    /// Strips HTML tags from JSON string values in request bodies.
    /// </summary>
    public static IApplicationBuilder UseInputSanitization(
        this IApplicationBuilder app,
        Action<InputSanitizationOptions>? configure = null
    )
    {
        var options = new InputSanitizationOptions();
        configure?.Invoke(options);
        return app.UseMiddleware<InputSanitizationMiddleware>(options);
    }
}

using System.Text;
using System.Text.Json;
using Core.Application.Localization;

namespace API.Middleware;

/// <summary>
/// Cookie refresh-token extraction and dual-token smuggling rejection helpers for
/// <see cref="CookieAuthMiddleware"/>.
/// </summary>
public partial class CookieAuthMiddleware
{
    private string? ResolveCookieRefreshToken(HttpContext context)
    {
        if (
            !string.IsNullOrEmpty(_cookieName)
            && context.Request.Cookies.TryGetValue(_cookieName, out var branded)
            && !string.IsNullOrEmpty(branded)
        )
        {
            return branded;
        }

        if (
            !string.IsNullOrEmpty(_options.CookieName)
            && context.Request.Cookies.TryGetValue(_options.CookieName, out var configured)
            && !string.IsNullOrEmpty(configured)
        )
        {
            return configured;
        }

        return
            context.Request.Cookies.TryGetValue("scr_refresh_token", out var fallback)
            && !string.IsNullOrEmpty(fallback)
            ? fallback
            : null;
    }

    private async Task<bool> TryInjectOrValidateRefreshCookieAsync(HttpContext context)
    {
        var cookieRefreshToken = ResolveCookieRefreshToken(context);
        if (string.IsNullOrEmpty(cookieRefreshToken))
        {
            return true;
        }

        context.Request.EnableBuffering();
        var bodyText = await new StreamReader(
            context.Request.Body,
            Encoding.UTF8,
            leaveOpen: true
        ).ReadToEndAsync(context.RequestAborted);
        context.Request.Body.Position = 0;

        if (string.IsNullOrWhiteSpace(bodyText))
        {
            var emptyPayload = JsonSerializer.SerializeToUtf8Bytes(
                new { refreshToken = cookieRefreshToken }
            );
            context.Request.Body = new MemoryStream(emptyPayload);
            context.Request.ContentLength = emptyPayload.Length;
            context.Request.ContentType = "application/json";
            context.Items[CookieConsumedContextKey] = true;
            return true;
        }

        var utf8Body = Encoding.UTF8.GetBytes(bodyText);

        try
        {
            if (HasDuplicateJsonProperty(utf8Body))
            {
                await WriteValidationErrorAsync(
                    context,
                    "Request body contains duplicate JSON properties."
                );
                return false;
            }

            using var doc = JsonDocument.Parse(utf8Body, new JsonDocumentOptions { MaxDepth = 64 });
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                context.Request.Body.Position = 0;
                return true;
            }

            using var output = new MemoryStream();
            await using (var writer = new Utf8JsonWriter(output))
            {
                writer.WriteStartObject();
                var trimmedCookie = cookieRefreshToken.Trim();

                foreach (var property in doc.RootElement.EnumerateObject())
                {
                    if (
                        string.Equals(
                            property.Name,
                            "refreshToken",
                            StringComparison.OrdinalIgnoreCase
                        )
                    )
                    {
                        if (property.Value.ValueKind == JsonValueKind.Null)
                        {
                            continue;
                        }

                        if (property.Value.ValueKind != JsonValueKind.String)
                        {
                            await WriteConflictingRefreshTokenErrorAsync(context);
                            return false;
                        }

                        var bodyToken = property.Value.GetString();
                        if (
                            !string.IsNullOrWhiteSpace(bodyToken)
                            && !string.Equals(
                                bodyToken.Trim(),
                                trimmedCookie,
                                StringComparison.Ordinal
                            )
                        )
                        {
                            await WriteConflictingRefreshTokenErrorAsync(context);
                            return false;
                        }

                        continue;
                    }

                    property.WriteTo(writer);
                }

                writer.WriteString("refreshToken", cookieRefreshToken);
                writer.WriteEndObject();
            }

            var modifiedBody = output.ToArray();
            context.Request.Body = new MemoryStream(modifiedBody);
            context.Request.ContentLength = modifiedBody.Length;
            context.Request.ContentType = "application/json";
            context.Items[CookieConsumedContextKey] = true;
            return true;
        }
        catch (JsonException)
        {
            context.Request.Body.Position = 0;
            return true;
        }
    }

    private static bool HasDuplicateJsonProperty(ReadOnlySpan<byte> utf8Json)
    {
        var reader = new Utf8JsonReader(utf8Json, new JsonReaderOptions { MaxDepth = 64 });
        var scopes = new Stack<HashSet<string>?>();

        while (reader.Read())
        {
            switch (reader.TokenType)
            {
                case JsonTokenType.StartObject:
                    scopes.Push(new HashSet<string>(StringComparer.Ordinal));
                    break;
                case JsonTokenType.StartArray:
                    scopes.Push(null);
                    break;
                case JsonTokenType.EndObject:
                case JsonTokenType.EndArray:
                    if (scopes.Count > 0)
                    {
                        scopes.Pop();
                    }
                    break;
                case JsonTokenType.PropertyName:
                    var propertyName = reader.GetString() ?? string.Empty;
                    if (
                        scopes.Count > 0
                        && scopes.Peek() is { } seenKeys
                        && !seenKeys.Add(propertyName)
                    )
                    {
                        return true;
                    }
                    break;
            }
        }

        return false;
    }

    private static Task WriteConflictingRefreshTokenErrorAsync(HttpContext context) =>
        WriteValidationErrorAsync(
            context,
            "Conflicting refresh tokens supplied in cookie and request body."
        );

    private static async Task WriteValidationErrorAsync(HttpContext context, string message)
    {
        if (context.Response.HasStarted)
        {
            return;
        }

        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        context.Response.ContentType = "application/json";
        var payload = JsonSerializer.Serialize(
            new
            {
                statusCode = StatusCodes.Status400BadRequest,
                errorCode = ErrorCodes.ValidationFailed,
                message,
                error = message,
            }
        );
        await context.Response.WriteAsync(payload, Encoding.UTF8, context.RequestAborted);
    }
}

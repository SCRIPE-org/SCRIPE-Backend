using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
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

        try
        {
            var jsonObj = !string.IsNullOrWhiteSpace(bodyText)
                ? JsonNode.Parse(bodyText) as JsonObject
                : new JsonObject();

            if (jsonObj is null)
            {
                return true;
            }

            var matchingKeys = jsonObj
                .Select(kvp => kvp.Key)
                .Where(k => string.Equals(k, "refreshToken", StringComparison.OrdinalIgnoreCase))
                .ToList();

            var trimmedCookie = cookieRefreshToken.Trim();
            foreach (var key in matchingKeys)
            {
                var node = jsonObj[key];
                if (node is null)
                {
                    continue;
                }

                if (
                    node is not JsonValue jsonValue
                    || !jsonValue.TryGetValue<string>(out var bodyToken)
                )
                {
                    await WriteConflictingRefreshTokenErrorAsync(context);
                    return false;
                }

                if (
                    !string.IsNullOrWhiteSpace(bodyToken)
                    && !string.Equals(bodyToken.Trim(), trimmedCookie, StringComparison.Ordinal)
                )
                {
                    await WriteConflictingRefreshTokenErrorAsync(context);
                    return false;
                }
            }

            foreach (var key in matchingKeys)
            {
                jsonObj.Remove(key);
            }

            jsonObj["refreshToken"] = cookieRefreshToken;
            var modifiedBody = Encoding.UTF8.GetBytes(jsonObj.ToJsonString());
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

    private static async Task WriteConflictingRefreshTokenErrorAsync(HttpContext context)
    {
        if (context.Response.HasStarted)
        {
            return;
        }

        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        context.Response.ContentType = "application/json";
        const string message = "Conflicting refresh tokens supplied in cookie and request body.";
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

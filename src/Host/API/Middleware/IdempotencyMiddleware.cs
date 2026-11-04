using Core.Application.Idempotency;

namespace API.Middleware;

/// <summary>
/// Unified HTTP ingress middleware that extracts client-supplied idempotency headers
/// (<c>Idempotency-Key</c>, <c>X-Idempotency-Key</c>, and <c>X-Request-Nonce</c>) in one
/// single place, populates the request-scoped <see cref="IIdempotencyContext"/>, and
/// guarantees emission of <c>Idempotency-Replayed: true</c> on replayed responses.
/// </summary>
public sealed class IdempotencyMiddleware
{
    private readonly RequestDelegate _next;

    public IdempotencyMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, IIdempotencyContext idempotencyContext)
    {
        var idempotencyKey = ExtractFirstHeaderValue(
            context.Request.Headers,
            IdempotencyConstants.HeaderName,
            IdempotencyConstants.LegacyHeaderName
        );

        var requestNonce = ExtractFirstHeaderValue(
            context.Request.Headers,
            IdempotencyConstants.NonceHeaderName
        );

        if (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            idempotencyContext.SetIdempotencyKey(idempotencyKey);
            context.Items[IdempotencyConstants.HttpContextKeyItem] = idempotencyKey;
        }

        if (!string.IsNullOrWhiteSpace(requestNonce))
        {
            idempotencyContext.SetRequestNonce(requestNonce);
            context.Items[IdempotencyConstants.HttpContextNonceItem] = requestNonce;
        }

        using var ambientScope = IdempotencyContext.BeginAmbientScope(idempotencyContext);

        context.Response.OnStarting(() =>
        {
            var isReplay =
                idempotencyContext.IsReplay
                || (
                    context.Items.TryGetValue(
                        IdempotencyConstants.HttpContextReplayedItem,
                        out var flag
                    )
                    && flag is true
                );

            if (isReplay)
            {
                context.Response.Headers[IdempotencyConstants.ReplayedHeaderName] = "true";
            }

            return Task.CompletedTask;
        });

        await _next(context);

        var completedAsReplay =
            idempotencyContext.IsReplay
            || (
                context.Items.TryGetValue(
                    IdempotencyConstants.HttpContextReplayedItem,
                    out var postFlag
                )
                && postFlag is true
            );

        if (completedAsReplay)
        {
            context.Items[IdempotencyConstants.HttpContextReplayedItem] = true;
            if (!context.Response.HasStarted)
            {
                context.Response.Headers[IdempotencyConstants.ReplayedHeaderName] = "true";
            }
        }
    }

    public static string? ExtractIdempotencyKey(HttpContext? context)
    {
        if (context is null)
        {
            return IdempotencyContext.Current?.IdempotencyKey;
        }

        var ambient = context.RequestServices?.GetService<IIdempotencyContext>() ?? IdempotencyContext.Current;
        if (!string.IsNullOrWhiteSpace(ambient?.IdempotencyKey))
        {
            return ambient.IdempotencyKey;
        }

        if (
            context.Items.TryGetValue(IdempotencyConstants.HttpContextKeyItem, out var cachedItem)
            && cachedItem is string cachedKey
            && !string.IsNullOrWhiteSpace(cachedKey)
        )
        {
            return cachedKey.Trim();
        }

        return ExtractFirstHeaderValue(
            context.Request.Headers,
            IdempotencyConstants.HeaderName,
            IdempotencyConstants.LegacyHeaderName
        );
    }

    private static string? ExtractFirstHeaderValue(
        IHeaderDictionary headers,
        params string[] headerNames
    )
    {
        foreach (var headerName in headerNames)
        {
            if (headers.TryGetValue(headerName, out var values))
            {
                var candidate = values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));
                if (!string.IsNullOrWhiteSpace(candidate))
                {
                    return candidate.Trim();
                }
            }
        }

        return null;
    }
}

/// <summary>
/// Extension methods for registering <see cref="IdempotencyMiddleware"/> in the HTTP pipeline.
/// </summary>
public static class IdempotencyMiddlewareExtensions
{
    /// <summary>
    /// Adds unified idempotency header extraction and replay header signaling to the request pipeline.
    /// </summary>
    public static IApplicationBuilder UseIdempotencyContext(this IApplicationBuilder builder)
    {
        return builder.UseMiddleware<IdempotencyMiddleware>();
    }
}

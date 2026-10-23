using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Core.Application.Abstractions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

namespace Core.Infrastructure.Security;

/// <summary>
/// Action filter that enforces request idempotency using the <c>Idempotency-Key</c>
/// (or <c>X-Idempotency-Key</c>) HTTP header backed by <see cref="ICacheService"/> and <see cref="IDistributedLock"/>.
/// Includes SHA-256 payload fingerprinting to reject key reuse across distinct request payloads.
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, Inherited = true, AllowMultiple = false)]
public sealed class IdempotentEndpointAttribute : Attribute, IAsyncActionFilter
{
    public int TtlMinutes { get; }

    public IdempotentEndpointAttribute(int ttlMinutes = 1440)
    {
        TtlMinutes = ttlMinutes;
    }

    private sealed record CachedIdempotentResponse(int StatusCode, object? Value, string PayloadHash);

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var httpContext = context.HttpContext;
        var key = httpContext.Request.Headers["Idempotency-Key"].FirstOrDefault()
            ?? httpContext.Request.Headers["X-Idempotency-Key"].FirstOrDefault();

        if (string.IsNullOrWhiteSpace(key))
        {
            await next();
            return;
        }

        var cache = httpContext.RequestServices.GetService<ICacheService>();
        var distributedLock = httpContext.RequestServices.GetService<IDistributedLock>();
        if (cache is null || distributedLock is null)
        {
            await next();
            return;
        }

        var currentUser = httpContext.RequestServices.GetService<ICurrentUser>();
        var actorScope = currentUser?.Id?.ToString() ?? "anon";
        var resourceKey = $"idempotency:{actorScope}:{httpContext.Request.Method}:{httpContext.Request.Path}:{key.Trim()}";
        var payloadJson = JsonSerializer.Serialize(context.ActionArguments);
        var payloadHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payloadJson)));

        var existing = await cache.GetAsync<CachedIdempotentResponse>(resourceKey, httpContext.RequestAborted);
        if (existing is not null)
        {
            if (!string.IsNullOrEmpty(existing.PayloadHash) && !string.Equals(existing.PayloadHash, payloadHash, StringComparison.Ordinal))
            {
                context.Result = new UnprocessableEntityObjectResult(new
                {
                    error = "Idempotency-Key has already been used with a different request payload."
                });
                return;
            }

            context.Result = new ObjectResult(existing.Value) { StatusCode = existing.StatusCode };
            return;
        }

        await using var lockHandle = await distributedLock.TryAcquireAsync(
            $"lock:{resourceKey}",
            TimeSpan.FromSeconds(30),
            httpContext.RequestAborted
        );

        if (lockHandle is null)
        {
            context.Result = new ConflictObjectResult(new
            {
                error = "A request with the same Idempotency-Key is currently being processed."
            });
            return;
        }

        var executed = await next();
        if (executed.Exception is null && executed.Result is ObjectResult objectResult)
        {
            var status = objectResult.StatusCode ?? StatusCodes.Status200OK;
            if (status is >= 200 and < 300)
            {
                await cache.SetAsync(
                    resourceKey,
                    new CachedIdempotentResponse(status, objectResult.Value, payloadHash),
                    TimeSpan.FromMinutes(TtlMinutes),
                    httpContext.RequestAborted
                );
            }
        }
    }
}

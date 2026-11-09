using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Core.Application.Behaviors;

/// <summary>
/// AstraFlow pipeline behavior that automatically dispatches webhook events
/// after successful command execution.
///
/// Commands opt-in by implementing:
///   - IWebhookEmitter (static event type)
///   - IWebhookEmitterDynamic (runtime-resolved event type)
///
/// Runs AFTER the handler succeeds. Webhook dispatch failures are logged
/// but never affect the main operation result.
///
/// Pipeline order: Logging → Caching → Validation → FeatureCheck → Handler → WebhookDispatch
/// </summary>
public sealed class WebhookDispatchBehavior<TRequest, TResponse>
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryptionService;
    private readonly ILogger<WebhookDispatchBehavior<TRequest, TResponse>> _logger;

    public WebhookDispatchBehavior(
        IServiceProvider serviceProvider,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryptionService,
        ILogger<WebhookDispatchBehavior<TRequest, TResponse>> logger
    )
    {
        _serviceProvider = serviceProvider;
        _currentUser = currentUser;
        _idEncryptionService = idEncryptionService;
        _logger = logger;
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken
    )
    {
        // Only process commands that opt-in via IWebhookEmitter or IWebhookEmitterDynamic
        if (request is not IWebhookEmitter && request is not IWebhookEmitterDynamic)
        {
            return await next();
        }

        if (!typeof(Result).IsAssignableFrom(typeof(TResponse)))
        {
            return await next();
        }

        // Execute the handler first
        var response = await next();

        // Only dispatch on fresh success (never re-dispatch webhooks on idempotent replay)
        if (response is not Result result || !result.IsSuccess || result.IsReplay())
            return response;

        // Resolve the event type
        string? eventType = null;

        if (request is IWebhookEmitter staticEmitter)
            eventType = staticEmitter.WebhookEventType;
        else if (request is IWebhookEmitterDynamic dynamicEmitter)
            eventType = dynamicEmitter.ResolveWebhookEventType();

        if (string.IsNullOrWhiteSpace(eventType))
            return response;

        // Fire-and-forget: dispatch webhook event
        try
        {
            var webhookService = _serviceProvider.GetService<IWebhookService>();
            if (webhookService is null)
            {
                // Webhook module not deployed — silently skip
                return response;
            }

            // Resolve event tenant ID (subject, not actor)
            var tenantId = ResolveEventTenantId(request);

            // Build payload with full context
            var payload = BuildPayload(request, response, eventType);
            payload["tenantId"] = tenantId?.ToString(); // Subject tenant
            payload["actorId"] = _currentUser.Id?.ToString(); // Who did this
            payload["actorTenantId"] = _currentUser.TenantId?.ToString(); // Actor's tenant

            await webhookService.DispatchAsync(eventType, payload, tenantId, cancellationToken);

            _logger.LogDebug(
                "Webhook event '{EventType}' dispatched for tenant {TenantId}",
                eventType,
                tenantId?.ToString() ?? "system"
            );
        }
        catch (Exception ex)
        {
            // NEVER let webhook dispatch failure affect the main operation
            _logger.LogWarning(
                ex,
                "Webhook dispatch failed for event '{EventType}' — main operation succeeded",
                eventType
            );
        }

        return response;
    }

    /// <summary>
    /// Build a serializable payload from the command and its result.
    /// Includes all public properties of the command + the result value if applicable.
    /// </summary>
    private static Dictionary<string, object?> BuildPayload(
        TRequest request,
        TResponse response,
        string eventType
    )
    {
        var payload = new Dictionary<string, object?>
        {
            ["event"] = eventType,
            ["timestamp"] = DateTimeOffset.UtcNow,
        };

        // Add command properties (excluding sensitive fields)
        var sensitiveFields = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Password",
            "PasswordHash",
            "Secret",
            "Token",
            "CurrentPassword",
            "NewPassword",
            "TwoFactorCode",
            "OtpCode",
        };

        foreach (var prop in typeof(TRequest).GetProperties())
        {
            if (sensitiveFields.Contains(prop.Name))
                continue;

            // Skip interface implementation properties
            if (
                prop.Name
                is "WebhookEventType"
                    or "CachePrefixesToInvalidate"
                    or "RequiredFeatureName"
                    or "FeatureName"
                    or "CheckType"
                    or "IdempotencyKey"
                    or "UsesModuleReceiptStore"
                    or "AllowNonceFallback"
                    or "OperationKey"
            )
                continue;

            try
            {
                payload[ToCamelCase(prop.Name)] = prop.GetValue(request);
            }
            catch
            {
                // Skip properties that throw on access
            }
        }

        // Add result value if it's a Result<T>
        var responseType = typeof(TResponse);
        if (
            responseType.IsGenericType
            && responseType.GetGenericTypeDefinition() == typeof(Result<>)
        )
        {
            var valueProp = responseType.GetProperty("Value");
            if (valueProp != null)
            {
                try
                {
                    payload["resultId"] = valueProp.GetValue(response);
                }
                catch
                {
                    // Skip if value access throws
                }
            }
        }

        return payload;
    }

    private static string ToCamelCase(string name) =>
        string.IsNullOrEmpty(name) ? name : char.ToLowerInvariant(name[0]) + name[1..];

    private Guid? ResolveEventTenantId(TRequest request)
    {
        // Priority 1: Explicit IWebhookTenantContext
        if (request is IWebhookTenantContext ctx)
            return ctx.WebhookTenantId;

        // Priority 2: Convention — command has a Guid? TenantId property
        var guidProp = typeof(TRequest).GetProperty("TenantId");
        if (guidProp != null && guidProp.PropertyType == typeof(Guid?))
        {
            var value = guidProp.GetValue(request);
            if (value is Guid guid)
                return guid;
        }

        // Priority 3: Convention — command has an encrypted string TenantId property
        var stringProp = typeof(TRequest).GetProperty("TenantId");
        if (stringProp != null && stringProp.PropertyType == typeof(string))
        {
            var value = stringProp.GetValue(request) as string;
            if (!string.IsNullOrEmpty(value))
            {
                var decryptedGuid = _idEncryptionService.TryDecrypt(value);
                if (decryptedGuid.HasValue)
                    return decryptedGuid.Value;
            }
        }

        // Priority 4: Fallback to actor's tenant
        return _currentUser.TenantId;
    }
}

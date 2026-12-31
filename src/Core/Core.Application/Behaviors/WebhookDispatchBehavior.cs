using System.Collections;
using System.Reflection;
using System.Text.Json.Serialization;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Abstractions;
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
    /// Build a sanitized serializable payload from the command and a safe identifier projection
    /// from its result, stripping all <c>[AuditRedacted]</c>, <c>[AstraSensitive]</c>,
    /// <c>[AstraRedact]</c>, and secret-bearing fields recursively.
    /// </summary>
    internal static Dictionary<string, object?> BuildPayload(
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

        var visited = new HashSet<object>(ReferenceEqualityComparer.Instance);
        foreach (
            var prop in typeof(TRequest).GetProperties(BindingFlags.Public | BindingFlags.Instance)
        )
        {
            if (ShouldSkipProperty(prop))
            {
                continue;
            }

            try
            {
                var rawValue = prop.GetValue(request);
                payload[ToCamelCase(prop.Name)] = SanitizeValue(rawValue, depth: 0, visited);
            }
            catch
            {
                // Skip properties that throw on access
            }
        }

        // Add only a safe scalar or object Id projection for Result<T> — never dump full DTOs.
        var responseType = typeof(TResponse);
        if (
            responseType.IsGenericType
            && responseType.GetGenericTypeDefinition() == typeof(Result<>)
        )
        {
            var valueProp = responseType.GetProperty("Value");
            if (valueProp is not null)
            {
                try
                {
                    var resultValue = valueProp.GetValue(response);
                    if (TryExtractSafeResultId(resultValue, out var safeResultId))
                    {
                        payload["resultId"] = safeResultId;
                    }
                }
                catch
                {
                    // Skip if value access throws
                }
            }
        }

        return payload;
    }

    private static bool TryExtractSafeResultId(object? value, out object? safeId)
    {
        safeId = null;
        if (value is null)
        {
            return false;
        }

        if (value is string or Guid or int or long)
        {
            safeId = value;
            return true;
        }

        var idProp = value.GetType().GetProperty("Id", BindingFlags.Public | BindingFlags.Instance);
        if (idProp is null || ShouldSkipProperty(idProp))
        {
            return false;
        }

        var candidate = idProp.GetValue(value);
        if (candidate is string or Guid or int or long)
        {
            safeId = candidate;
            return true;
        }

        return false;
    }

    private static object? SanitizeValue(
        object? value,
        int depth,
        HashSet<object> visited
    )
    {
        if (value is null)
        {
            return null;
        }

        if (
            value is string
            || value is bool
            || value is Guid
            || value is DateTime
            || value is DateTimeOffset
            || value is DateOnly
            || value is TimeOnly
            || value is decimal
            || value.GetType().IsPrimitive
            || value.GetType().IsEnum
        )
        {
            return value;
        }

        if (depth >= 4)
        {
            return null;
        }

        if (!visited.Add(value))
        {
            return null;
        }

        try
        {
            if (value is IDictionary dictionary)
            {
                var dictResult = new Dictionary<string, object?>(StringComparer.Ordinal);
                foreach (DictionaryEntry entry in dictionary)
                {
                    var key = entry.Key?.ToString();
                    if (string.IsNullOrWhiteSpace(key) || IsSensitiveFieldName(key))
                    {
                        continue;
                    }

                    dictResult[ToCamelCase(key)] = SanitizeValue(entry.Value, depth + 1, visited);
                }

                return dictResult;
            }

            if (value is IEnumerable enumerable)
            {
                var listResult = new List<object?>();
                var count = 0;
                foreach (var item in enumerable)
                {
                    if (count++ >= 100)
                    {
                        break;
                    }

                    listResult.Add(SanitizeValue(item, depth + 1, visited));
                }

                return listResult;
            }

            var objResult = new Dictionary<string, object?>(StringComparer.Ordinal);
            foreach (
                var prop in value.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance)
            )
            {
                if (ShouldSkipProperty(prop))
                {
                    continue;
                }

                object? propValue;
                try
                {
                    propValue = prop.GetValue(value);
                }
                catch
                {
                    continue;
                }

                objResult[ToCamelCase(prop.Name)] = SanitizeValue(propValue, depth + 1, visited);
            }

            return objResult;
        }
        finally
        {
            visited.Remove(value);
        }
    }

    private static bool ShouldSkipProperty(PropertyInfo prop)
    {
        if (prop.GetMethod is null || !prop.GetMethod.IsPublic || prop.GetIndexParameters().Length > 0)
        {
            return true;
        }

        if (
            prop.Name
            is "WebhookEventType"
                or "CachePrefixesToInvalidate"
                or "RequiredFeatureName"
                or "RequiredFeatureNames"
                or "FeatureName"
                or "CheckType"
                or "IdempotencyKey"
                or "UsesModuleReceiptStore"
                or "AllowNonceFallback"
                or "OperationKey"
                or "RestrictableResources"
                or "Operation"
                or "ActorKey"
        )
        {
            return true;
        }

        if (prop.IsDefined(typeof(JsonIgnoreAttribute), inherit: true))
        {
            return true;
        }

        foreach (var attr in prop.GetCustomAttributes(inherit: true))
        {
            var attrName = attr.GetType().Name;
            if (
                attrName
                is nameof(AuditRedactedAttribute)
                    or "AstraSensitiveAttribute"
                    or "AstraRedactAttribute"
            )
            {
                return true;
            }
        }

        return IsSensitiveFieldName(prop.Name);
    }

    private static bool IsSensitiveFieldName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return true;
        }

        var lower = name.Trim().ToLowerInvariant();
        string[] blockedSubstrings =
        [
            "password",
            "secret",
            "token",
            "apikey",
            "rawkey",
            "keyhash",
            "privatekey",
            "signingkey",
            "encryptionkey",
            "salt",
            "pin",
            "otp",
            "cvv",
            "iban",
            "securitystamp",
            "totp",
            "recoverycode",
            "backupcode",
            "connectionstring",
            "authorization",
            "credential",
        ];

        foreach (var marker in blockedSubstrings)
        {
            if (lower.Contains(marker, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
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

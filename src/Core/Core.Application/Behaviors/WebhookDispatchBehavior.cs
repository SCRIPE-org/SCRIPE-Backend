using System.Collections;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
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
                    if (TryExtractSafeResultId(request, resultValue, out var safeResultId))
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

    private static bool TryExtractSafeResultId(
        TRequest request,
        object? value,
        out object? safeId
    )
    {
        safeId = null;
        if (value is null)
        {
            return false;
        }

        if (value is string str)
        {
            if (request is IContainsSecretsInResponse || ContainsSecretValue(str))
            {
                return false;
            }

            safeId = str;
            return true;
        }

        if (value is Guid or int or long)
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
        if (candidate is string idStr)
        {
            if (ContainsSecretValue(idStr))
            {
                return false;
            }

            safeId = idStr;
            return true;
        }

        if (candidate is Guid or int or long)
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

        if (value is string str)
        {
            return SanitizeString(str);
        }

        if (
            value is bool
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

        if (value is JsonElement jsonElement)
        {
            return SanitizeJsonElement(jsonElement, depth);
        }

        if (value is JsonNode jsonNode)
        {
            return SanitizeJsonNode(jsonNode, depth);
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

            if (
                TrySanitizeGenericDictionaryOrPairs(
                    value,
                    depth,
                    visited,
                    out var genericDictResult
                )
            )
            {
                return genericDictResult;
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
                or "RestrictableResource"
                or "RestrictableResources"
                or "EnforceStrictStepUp"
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

    private static bool TrySanitizeGenericDictionaryOrPairs(
        object value,
        int depth,
        HashSet<object> visited,
        out Dictionary<string, object?>? sanitized
    )
    {
        sanitized = null;
        var type = value.GetType();
        var isPairCollection = false;
        foreach (var iface in type.GetInterfaces())
        {
            if (!iface.IsGenericType)
            {
                continue;
            }

            var def = iface.GetGenericTypeDefinition();
            if (
                def == typeof(IDictionary<,>)
                || def == typeof(IReadOnlyDictionary<,>)
                || (
                    def == typeof(IEnumerable<>)
                    && iface.GetGenericArguments()[0].IsGenericType
                    && iface.GetGenericArguments()[0].GetGenericTypeDefinition()
                        == typeof(KeyValuePair<,>)
                )
            )
            {
                isPairCollection = true;
                break;
            }
        }

        if (!isPairCollection || value is not IEnumerable pairEnumerable)
        {
            return false;
        }

        sanitized = new Dictionary<string, object?>(StringComparer.Ordinal);
        PropertyInfo? keyProp = null;
        PropertyInfo? valueProp = null;
        foreach (var entry in pairEnumerable)
        {
            if (entry is null)
            {
                continue;
            }

            var entryType = entry.GetType();
            keyProp ??= entryType.GetProperty("Key");
            valueProp ??= entryType.GetProperty("Value");
            var key = keyProp?.GetValue(entry)?.ToString();
            if (string.IsNullOrWhiteSpace(key) || IsSensitiveFieldName(key))
            {
                continue;
            }

            var entryValue = valueProp?.GetValue(entry);
            sanitized[ToCamelCase(key)] = SanitizeValue(entryValue, depth + 1, visited);
        }

        return true;
    }

    private static object? SanitizeJsonElement(JsonElement element, int depth)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Null:
            case JsonValueKind.Undefined:
                return null;
            case JsonValueKind.True:
                return true;
            case JsonValueKind.False:
                return false;
            case JsonValueKind.String:
                var str = element.GetString();
                return str is null ? null : SanitizeString(str);
            case JsonValueKind.Number:
                if (element.TryGetInt64(out var l))
                {
                    return l;
                }

                return element.TryGetDecimal(out var d) ? d : element.GetDouble();
            case JsonValueKind.Object:
                if (depth >= 4)
                {
                    return null;
                }

                var dict = new Dictionary<string, object?>(StringComparer.Ordinal);
                foreach (var prop in element.EnumerateObject())
                {
                    if (string.IsNullOrWhiteSpace(prop.Name) || IsSensitiveFieldName(prop.Name))
                    {
                        continue;
                    }

                    dict[ToCamelCase(prop.Name)] = SanitizeJsonElement(prop.Value, depth + 1);
                }

                return dict;
            case JsonValueKind.Array:
                if (depth >= 4)
                {
                    return null;
                }

                var list = new List<object?>();
                var count = 0;
                foreach (var item in element.EnumerateArray())
                {
                    if (count++ >= 100)
                    {
                        break;
                    }

                    list.Add(SanitizeJsonElement(item, depth + 1));
                }

                return list;
            default:
                return null;
        }
    }

    private static object? SanitizeJsonNode(JsonNode node, int depth)
    {
        if (node is JsonObject obj)
        {
            if (depth >= 4)
            {
                return null;
            }

            var dict = new Dictionary<string, object?>(StringComparer.Ordinal);
            foreach (var kvp in obj)
            {
                if (string.IsNullOrWhiteSpace(kvp.Key) || IsSensitiveFieldName(kvp.Key))
                {
                    continue;
                }

                dict[ToCamelCase(kvp.Key)] =
                    kvp.Value is null ? null : SanitizeJsonNode(kvp.Value, depth + 1);
            }

            return dict;
        }

        if (node is JsonArray array)
        {
            if (depth >= 4)
            {
                return null;
            }

            var list = new List<object?>();
            var count = 0;
            foreach (var item in array)
            {
                if (count++ >= 100)
                {
                    break;
                }

                list.Add(item is null ? null : SanitizeJsonNode(item, depth + 1));
            }

            return list;
        }

        if (node is JsonValue jsonValue)
        {
            if (jsonValue.TryGetValue<string>(out var s))
            {
                return SanitizeString(s);
            }

            if (jsonValue.TryGetValue<bool>(out var b))
            {
                return b;
            }

            if (jsonValue.TryGetValue<long>(out var l))
            {
                return l;
            }

            if (jsonValue.TryGetValue<decimal>(out var d))
            {
                return d;
            }

            if (jsonValue.TryGetValue<double>(out var dbl))
            {
                return dbl;
            }
        }

        return SanitizeJsonElement(JsonSerializer.SerializeToElement(node), depth);
    }

    private static string SanitizeString(string value) =>
        ContainsSecretValue(value) ? "[REDACTED]" : value;

    private static bool ContainsSecretValue(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return false;
        }

        string[] markers =
        [
            "sk_live_",
            "sk_test_",
            "rk_live_",
            "sc_live_",
            "sc_test_",
            "sc_whsec_",
            "scr_pat_",
            "whsec_",
            "enc:",
            "ghp_",
            "github_pat_",
            "bearer ",
        ];

        foreach (var marker in markers)
        {
            if (value.Contains(marker, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsSensitiveFieldName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return true;
        }

        var sb = new StringBuilder(name.Length);
        foreach (var ch in name)
        {
            if (ch is not '_' and not '-' and not ' ')
            {
                sb.Append(char.ToLowerInvariant(ch));
            }
        }

        var normalized = sb.ToString();
        if (normalized.Length == 0)
        {
            return true;
        }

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
            "twofactor",
            "mfacode",
            "verificationcode",
            "authcode",
            "passcode",
            "onetimepassword",
        ];

        foreach (var marker in blockedSubstrings)
        {
            if (normalized.Contains(marker, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return ContainsSensitiveWholeToken(name);
    }

    private static bool ContainsSensitiveWholeToken(string name)
    {
        var tokenStart = -1;
        for (var i = 0; i <= name.Length; i++)
        {
            var isEnd = i == name.Length;
            var ch = isEnd ? '\0' : name[i];
            var isWordChar = !isEnd && char.IsLetterOrDigit(ch);

            if (tokenStart >= 0)
            {
                var startsNewCamelToken =
                    isWordChar
                    && char.IsUpper(ch)
                    && (
                        char.IsLower(name[i - 1])
                        || char.IsDigit(name[i - 1])
                        || (
                            char.IsUpper(name[i - 1])
                            && i + 1 < name.Length
                            && char.IsLower(name[i + 1])
                        )
                    );

                if (!isWordChar || startsNewCamelToken)
                {
                    var token = name[tokenStart..i];
                    if (
                        token.Equals("pin", StringComparison.OrdinalIgnoreCase)
                        || token.Equals("pincode", StringComparison.OrdinalIgnoreCase)
                    )
                    {
                        return true;
                    }

                    tokenStart = isWordChar ? i : -1;
                    continue;
                }
            }
            else if (isWordChar)
            {
                tokenStart = i;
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

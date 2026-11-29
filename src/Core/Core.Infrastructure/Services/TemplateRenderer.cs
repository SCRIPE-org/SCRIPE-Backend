using System.Collections;
using System.Net;
using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Emails;
using Core.Application.Features.Html;
using Core.Domain.Abstractions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Scriban;
using Scriban.Runtime;

namespace Core.Infrastructure.Services;

/// <summary>
/// Renders message templates using the Scriban template engine with bounded execution limits,
/// scalar HTML encoding, URL scheme validation, and cache eviction support.
/// </summary>
public sealed class TemplateRenderer : ITemplateRenderer
{
    private const int MaxScribanLoopIterations = 100;
    private const int MaxScribanRecursionDepth = 20;
    private const int MaxScribanOutputLength = 100_000;

    private readonly IMessageTemplateRepository _templateRepository;
    private readonly IMemoryCache _cache;
    private readonly ILogger<TemplateRenderer> _logger;
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);

    public TemplateRenderer(
        IMessageTemplateRepository templateRepository,
        IMemoryCache cache,
        ILogger<TemplateRenderer> logger
    )
    {
        _templateRepository = templateRepository;
        _cache = cache;
        _logger = logger;
    }

    public void InvalidateCache(string key, string language, Guid? tenantId = null)
    {
        if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(language))
            return;

        _cache.Remove(BuildCacheKey(key, language, tenantId));
        _cache.Remove(BuildCacheKey(key, language, null));
    }

    private static string BuildCacheKey(string key, string language, Guid? tenantId) =>
        $"template:{key}:{language}:{tenantId}";

    public async Task<RenderedMessage> RenderAsync(
        string key,
        string language,
        Dictionary<string, object> data,
        Guid? tenantId = null,
        CancellationToken ct = default
    )
    {
        var cacheKey = BuildCacheKey(key, language, tenantId);

        var template = await _cache.GetOrCreateAsync(
            cacheKey,
            async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = CacheDuration;
                return await _templateRepository.GetByKeyAsync(key, language, tenantId, ct);
            }
        );

        if (template == null || !template.IsActive)
        {
            _logger.LogWarning(
                "Template not found or inactive: Key={Key}, Language={Language}, TenantId={TenantId}",
                key,
                language,
                tenantId
            );
            throw new InvalidOperationException(
                $"Message template '{key}' not found for language '{language}'."
            );
        }

        var isHtmlEmail = template.Channel == Core.Domain.Entities.MessageChannel.Email;
        var isPlatformTemplate = isHtmlEmail && template.TenantId == null;

        var renderedSubject =
            template.Subject != null
                ? EmailHeaderSanitizer.Sanitize(
                    RenderWithScriban(template.Subject, data, encodeScalarsForHtml: false)
                )
                : null;
        var renderedBody = RenderWithScriban(
            template.Body,
            data,
            encodeScalarsForHtml: isHtmlEmail
        );

        // Tenant-custom email templates are sanitized post-render; trusted platform-global
        // templates keep their ScripeEmailTheme dark-mode/mobile <style> wrapper after scalar encoding.
        if (isHtmlEmail && !isPlatformTemplate)
        {
            renderedBody = HtmlAllowlistSanitizer.SanitizeEmail(renderedBody);
        }

        _logger.LogDebug(
            "Rendered template: Key={Key}, Language={Language}, PlaceholderCount={Count}",
            key,
            language,
            data.Count
        );

        return new RenderedMessage(renderedSubject, renderedBody, isPlatformTemplate);
    }

    /// <inheritdoc />
    public RenderedMessage RenderRaw(string? subject, string body, Dictionary<string, object>? data)
    {
        var safeData = data ?? new Dictionary<string, object>();
        var renderedSubject =
            subject != null
                ? EmailHeaderSanitizer.Sanitize(
                    RenderWithScriban(subject, safeData, encodeScalarsForHtml: false)
                )
                : null;
        var renderedBody = HtmlAllowlistSanitizer.SanitizeEmail(
            RenderWithScriban(body, safeData, encodeScalarsForHtml: true)
        );

        return new RenderedMessage(renderedSubject, renderedBody, IsPlatformTemplate: false);
    }

    private static string RenderWithScriban(
        string templateText,
        Dictionary<string, object> data,
        bool encodeScalarsForHtml
    )
    {
        var parsedTemplate = Template.Parse(templateText);

        if (parsedTemplate.HasErrors)
        {
            var result = templateText;
            foreach (var kvp in data)
            {
                var rawVal = SanitizeScalarValue(
                    kvp.Key,
                    kvp.Value?.ToString() ?? string.Empty,
                    encodeScalarsForHtml
                );
                result = result.Replace($"{{{{{kvp.Key}}}}}", rawVal);
            }
            return result;
        }

        var scriptObject = BuildSafeScriptObject(data, encodeScalarsForHtml, depth: 0);

        var context = new TemplateContext
        {
            LoopLimit = MaxScribanLoopIterations,
            RecursiveLimit = MaxScribanRecursionDepth,
            LimitToString = MaxScribanOutputLength,
            StrictVariables = false,
            // Prevent arbitrary CLR property/method reflection on untrusted objects
            MemberFilter = _ => false,
        };
        context.PushGlobal(scriptObject);

        return parsedTemplate.Render(context);
    }

    private static ScriptObject BuildSafeScriptObject(
        IDictionary<string, object> source,
        bool encodeScalarsForHtml,
        int depth
    )
    {
        var scriptObject = new ScriptObject();
        if (depth > 5)
            return scriptObject;

        foreach (var kvp in source)
        {
            scriptObject[kvp.Key] = ConvertSafeValue(
                kvp.Key,
                kvp.Value,
                encodeScalarsForHtml,
                depth
            );
        }

        return scriptObject;
    }

    private static object? ConvertSafeValue(
        string key,
        object? value,
        bool encodeScalarsForHtml,
        int depth
    )
    {
        if (value is null || depth > 5)
            return null;

        return value switch
        {
            string s => SanitizeScalarValue(key, s, encodeScalarsForHtml),
            bool or int or long or double or float or decimal => value,
            DateTime dt => dt.ToString("O"),
            DateTimeOffset dto => dto.ToString("O"),
            Guid g => g.ToString(),
            JsonElement je => ConvertJsonElement(key, je, encodeScalarsForHtml, depth),
            IDictionary<string, object> dict => BuildSafeScriptObject(
                dict,
                encodeScalarsForHtml,
                depth + 1
            ),
            IDictionary<string, string> strDict => BuildSafeScriptObject(
                strDict.ToDictionary(k => k.Key, v => (object)v.Value),
                encodeScalarsForHtml,
                depth + 1
            ),
            IEnumerable enumerable when value is not string => enumerable
                .Cast<object?>()
                .Take(MaxScribanLoopIterations)
                .Select(item => ConvertSafeValue(key, item, encodeScalarsForHtml, depth + 1))
                .ToList(),
            _ => SanitizeScalarValue(key, value.ToString() ?? string.Empty, encodeScalarsForHtml),
        };
    }

    private static object? ConvertJsonElement(
        string key,
        JsonElement element,
        bool encodeScalarsForHtml,
        int depth
    )
    {
        if (depth > 5)
            return null;

        return element.ValueKind switch
        {
            JsonValueKind.String => SanitizeScalarValue(
                key,
                element.GetString() ?? string.Empty,
                encodeScalarsForHtml
            ),
            JsonValueKind.Number => element.TryGetInt64(out var l) ? l : element.GetDouble(),
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Null or JsonValueKind.Undefined => null,
            JsonValueKind.Object => BuildSafeScriptObject(
                element
                    .EnumerateObject()
                    .ToDictionary(p => p.Name, p => (object)p.Value),
                encodeScalarsForHtml,
                depth + 1
            ),
            JsonValueKind.Array => element
                .EnumerateArray()
                .Take(MaxScribanLoopIterations)
                .Select(item => ConvertJsonElement(key, item, encodeScalarsForHtml, depth + 1))
                .ToList(),
            _ => string.Empty,
        };
    }

    private static string SanitizeScalarValue(string key, string raw, bool encodeScalarsForHtml)
    {
        if (!encodeScalarsForHtml)
            return raw;

        if (
            key.EndsWith("Url", StringComparison.OrdinalIgnoreCase)
            || key.EndsWith("Link", StringComparison.OrdinalIgnoreCase)
            || key.EndsWith("Href", StringComparison.OrdinalIgnoreCase)
        )
        {
            raw = EmailSecurityPolicies.SafeHttpUrl(raw);
        }

        return WebUtility.HtmlEncode(raw);
    }
}
